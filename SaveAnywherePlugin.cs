using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ThiefSaveAnywhere
{
    /// <summary>
    /// 小偷模拟器 (Thief Simulator) —— 随时存档插件 v1.2
    ///
    /// 原版没有手动存档：SaveController.Save() 只在离开街区、销赃、购物、旅行等
    /// 固定触发点被调用。本插件把同一个存档函数挂到热键上。
    ///
    /// v1.2：按用户要求移除暂停菜单里的存档面板与游戏内改键功能，只保留键盘热键
    ///       （默认分号键 ;）。按键自检日志默认关闭，需要排错时再打开。
    /// v1.1：修掉两个致命问题 —— 自己实现热键判断（BepInEx 的 IsDown 要求其它键
    ///       全部松开，走路按着 W 时热键失效）；默认键从 F5 改为标点键
    ///       （笔记本 F 区常被固件当作音量/亮度键，游戏收不到）。
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class SaveAnywherePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.thiefsimulator.saveanywhere";
        public const string PluginName = "Save Anywhere";
        public const string PluginVersion = "1.2.0";

        internal static ManualLogSource Log;
        internal static SaveAnywherePlugin Instance;

        // ---- 配置 ----
        private ConfigEntry<KeyboardShortcut> cfgSaveKey;
        private ConfigEntry<KeyboardShortcut> cfgLoadKey;
        private ConfigEntry<float> cfgAutoSaveMinutes;
        private ConfigEntry<bool> cfgSaveOnPause;
        private ConfigEntry<bool> cfgSaveOnExit;
        private ConfigEntry<bool> cfgAllowChase;
        private ConfigEntry<bool> cfgAllowMinigame;
        private ConfigEntry<bool> cfgAllowCutscene;
        private ConfigEntry<bool> cfgShowMessages;
        private ConfigEntry<float> cfgMessageSeconds;
        private ConfigEntry<bool> cfgShowStartupHint;
        private ConfigEntry<bool> cfgLogKeys;

        // ---- 运行时状态 ----
        private string msg = string.Empty;
        private bool msgIsError;
        private float msgUntil;
        private float nextAutoSave;
        private bool hintShown;
        private readonly HashSet<KeyCode> loggedKeys = new HashSet<KeyCode>();

        // ---- 界面 ----
        private Font uiFont;
        private GUIStyle toastStyle;

        private static KeyCode[] allKeys;

        private float AutoSaveIntervalSeconds
        {
            get
            {
                float minutes = cfgAutoSaveMinutes != null ? cfgAutoSaveMinutes.Value : 0f;
                return Mathf.Max(15f, minutes * 60f);
            }
        }

        private string SaveKeyName
        {
            get
            {
                try
                {
                    if (cfgSaveKey == null)
                    {
                        return "未配置";
                    }

                    KeyboardShortcut sc = cfgSaveKey.Value;
                    if (sc.MainKey == KeyCode.None)
                    {
                        return "已禁用";
                    }

                    string prefix = string.Empty;
                    if (sc.Modifiers != null)
                    {
                        foreach (KeyCode m in sc.Modifiers)
                        {
                            prefix += KeyDisplayName(m) + " + ";
                        }
                    }

                    return prefix + KeyDisplayName(sc.MainKey);
                }
                catch
                {
                    return "?";
                }
            }
        }

        // ================= 生命周期 =================

        private void Awake()
        {
            Log = Logger;
            Instance = this;

            try
            {
                BindConfig();
            }
            catch (Exception e)
            {
                Log.LogError("读取配置失败，使用默认值: " + e);
            }

            try
            {
                new Harmony(PluginGuid).PatchAll(typeof(SaveAnywherePlugin));
            }
            catch (Exception e)
            {
                Log.LogWarning("Harmony 补丁未能全部加载（热键存档不受影响）: " + e);
            }

            try
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                GameStatesController.OnPauseEvent += OnGamePaused;
            }
            catch (Exception e)
            {
                Log.LogWarning("注册场景 / 暂停事件失败: " + e);
            }

            nextAutoSave = Time.unscaledTime + AutoSaveIntervalSeconds;

            Log.LogInfo(string.Format(
                "{0} v{1} 已载入 | 存档热键 = {2} | 读档热键 = {3} | 自动存档 = {4} | 暂停时存档 = {5} | 退出前存档 = {6} | 按键自检日志 = {7} | 存档目录 = {8}",
                PluginName,
                PluginVersion,
                SaveKeyName,
                DescribeLoad(),
                (cfgAutoSaveMinutes != null && cfgAutoSaveMinutes.Value > 0f) ? cfgAutoSaveMinutes.Value + " 分钟" : "关闭",
                On(cfgSaveOnPause),
                On(cfgSaveOnExit),
                On(cfgLogKeys),
                SafePersistentDataPath()));
            Log.LogInfo("用法：游戏里任意时刻按 " + SaveKeyName + " 存档；读档用暂停菜单的 Load Checkpoint。");
        }

        private void BindConfig()
        {
            cfgSaveKey = Config.Bind("Keys", "QuickSave", new KeyboardShortcut(KeyCode.Semicolon),
                "随时存档热键，默认是分号键 ; （右手区，游戏没占用）。也可以写组合键，例如 LeftControl + Semicolon；写 None 表示禁用。"
                + "键名用 Unity 的 KeyCode 写法，例如 F5 / Insert / Quote / Slash。");

            cfgLoadKey = Config.Bind("Keys", "QuickLoad", KeyboardShortcut.Empty,
                "读取最近一次存档的热键，等同暂停菜单的 Load Checkpoint。默认 None（关闭），怕误触丢进度。");

            cfgAutoSaveMinutes = Config.Bind("AutoSave", "IntervalMinutes", 0f,
                "每隔多少分钟自动存一次档；只在可存档状态下执行。0 = 关闭。");

            cfgSaveOnPause = Config.Bind("AutoSave", "SaveOnPause", false,
                "游戏进入暂停状态时自动存一次档（按 Esc 开暂停菜单、打开背包 / 商店 / 电话等界面都算）。");

            cfgSaveOnExit = Config.Bind("Rules", "SaveBeforeExit", true,
                "在暂停菜单点“退出游戏”或“更换存档 / 返回主菜单”之前自动存一次档。");

            cfgAllowChase = Config.Bind("Rules", "AllowDuringPoliceChase", false,
                "原版在警察 / 电工赶来时禁止存档（防止靠读档逃脱追捕）。打开此项则强制存档，属于作弊式用法。");

            cfgAllowMinigame = Config.Bind("Rules", "AllowDuringMinigame", true,
                "开锁、拆车、偷车等小游戏进行中是否允许存档。");

            cfgAllowCutscene = Config.Bind("Rules", "AllowDuringCutscene", false,
                "过场动画中是否允许存档。一般不建议打开。");

            cfgShowMessages = Config.Bind("UI", "ShowMessages", true,
                "存档成功 / 失败时在屏幕上显示提示文字。");

            cfgMessageSeconds = Config.Bind("UI", "MessageSeconds", 2.5f,
                "屏幕提示停留多少秒后消失。");

            cfgShowStartupHint = Config.Bind("UI", "ShowStartupHint", true,
                "进入游戏场景后显示一次操作提示。");

            cfgLogKeys = Config.Bind("Debug", "LogKeyPresses", false,
                "排错用：把游戏实际收到的按键写进 BepInEx\\LogOutput.log（每个键只记一次）。"
                + "热键失灵时打开它，日志里会出现“[按键自检] 游戏收到按键: XXX”，就能知道该换哪个键。平时可关。");
        }

        private void Update()
        {
            try
            {
                if (cfgLogKeys != null && cfgLogKeys.Value)
                {
                    LogPressedKeys();
                }

                if (IsHotkeyDown(cfgSaveKey))
                {
                    RequestSave("手动");
                }
                else if (IsHotkeyDown(cfgLoadKey))
                {
                    RequestLoad();
                }

                if (cfgAutoSaveMinutes != null && cfgAutoSaveMinutes.Value > 0f && Time.unscaledTime >= nextAutoSave)
                {
                    nextAutoSave = Time.unscaledTime + AutoSaveIntervalSeconds;
                    RequestSave("自动");
                }
            }
            catch (Exception e)
            {
                Log.LogError(e);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                string n = scene.name;
                Log.LogInfo("场景已载入: " + n);
                nextAutoSave = Time.unscaledTime + AutoSaveIntervalSeconds;

                if (!hintShown && cfgShowStartupHint != null && cfgShowStartupHint.Value
                    && n != "mainmenu" && n != "loading")
                {
                    hintShown = true;
                    ShowMessage("随时存档已启用：按 " + SaveKeyName + " 存档", false, 6f);
                }
            }
            catch (Exception e)
            {
                Log.LogError("场景载入回调出错: " + e);
            }
        }

        private void OnGamePaused()
        {
            try
            {
                if (cfgSaveOnPause == null || !cfgSaveOnPause.Value)
                {
                    return;
                }

                RequestSave("暂停时");
            }
            catch (Exception e)
            {
                Log.LogError("暂停时存档出错: " + e);
            }
        }

        // ================= 按键 =================

        /// <summary>
        /// 自己实现的热键判断。BepInEx 的 KeyboardShortcut.IsDown() 会要求
        /// “按下热键时其它键盘按键都没被按住”，玩家一边按着 W 走路一边存档时
        /// 就会完全失效，所以这里只检查主键按下 + 配置的修饰键处于按下状态。
        /// </summary>
        private static bool IsHotkeyDown(ConfigEntry<KeyboardShortcut> entry)
        {
            try
            {
                if (entry == null)
                {
                    return false;
                }

                KeyboardShortcut sc = entry.Value;
                KeyCode main = sc.MainKey;
                if (main == KeyCode.None)
                {
                    return false;
                }

                if (!UnityInput.Current.GetKeyDown(main))
                {
                    return false;
                }

                if (sc.Modifiers != null)
                {
                    foreach (KeyCode m in sc.Modifiers)
                    {
                        if (!UnityInput.Current.GetKey(m))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                Log.LogError("热键检测出错: " + e);
                return false;
            }
        }

        /// <summary>把游戏实际收到的按键记进日志（每个键只记一次），用于排查热键失灵。</summary>
        private void LogPressedKeys()
        {
            foreach (KeyCode kc in GetAllKeys())
            {
                if (loggedKeys.Contains(kc))
                {
                    continue;
                }

                if (UnityInput.Current.GetKeyDown(kc))
                {
                    loggedKeys.Add(kc);
                    Log.LogInfo("[按键自检] 游戏收到按键: " + kc + " —— 这个键能正常传到游戏，可以用作存档键");
                }
            }
        }

        private static KeyCode[] GetAllKeys()
        {
            if (allKeys == null)
            {
                List<KeyCode> list = new List<KeyCode>();
                foreach (KeyCode kc in Enum.GetValues(typeof(KeyCode)))
                {
                    int v = (int)kc;
                    if (v <= 0 || v >= (int)KeyCode.Mouse0)
                    {
                        continue;   // 排除 None、鼠标键、手柄键
                    }

                    list.Add(kc);
                }

                allKeys = list.ToArray();
            }

            return allKeys;
        }

        private static string KeyDisplayName(KeyCode kc)
        {
            switch (kc)
            {
                case KeyCode.Semicolon: return "分号 ;";
                case KeyCode.Quote: return "引号 '";
                case KeyCode.Comma: return "逗号 ,";
                case KeyCode.Period: return "句号 .";
                case KeyCode.Slash: return "斜杠 /";
                case KeyCode.Backslash: return "反斜杠 \\";
                case KeyCode.Minus: return "减号 -";
                case KeyCode.Equals: return "等号 =";
                case KeyCode.LeftBracket: return "左方括号 [";
                case KeyCode.RightBracket: return "右方括号 ]";
                case KeyCode.BackQuote: return "反引号 `";
                case KeyCode.Space: return "空格";
                case KeyCode.Return: return "回车";
                case KeyCode.KeypadEnter: return "小键盘回车";
                case KeyCode.Escape: return "Esc";
                case KeyCode.Tab: return "Tab";
                case KeyCode.LeftShift: return "左Shift";
                case KeyCode.RightShift: return "右Shift";
                case KeyCode.LeftControl: return "左Ctrl";
                case KeyCode.RightControl: return "右Ctrl";
                case KeyCode.LeftAlt: return "左Alt";
                case KeyCode.RightAlt: return "右Alt";
                default: return kc.ToString();
            }
        }

        // ================= 存档 / 读档 =================

        /// <summary>真正执行存档：直接调用游戏自己的 SaveController.Save()。</summary>
        internal void RequestSave(string tag)
        {
            string reason;
            if (!CanSaveNow(out reason))
            {
                if (tag != "自动")
                {
                    ShowMessage(tag + "存档被跳过：" + reason, true, 4f);
                    Log.LogWarning(tag + "存档被跳过：" + reason);
                }
                else
                {
                    Log.LogInfo("自动存档跳过：" + reason);
                }

                return;
            }

            string sceneName = "unknown";
            try
            {
                sceneName = SceneManager.GetActiveScene().name;
            }
            catch
            {
                // 仅用于日志与提示
            }

            PlayerController pc = null;
            bool hadPolice = false;
            bool hadElectrician = false;
            bool forced = false;

            try
            {
                pc = PlayerController.instance;
                if (pc != null && (pc.isPoliceIncoming || pc.isElectricianIncoming)
                    && cfgAllowChase != null && cfgAllowChase.Value)
                {
                    // 原版 Save() 开头会因为这两个标志直接 return，
                    // 这里临时清掉再还原，等价于“强制存档”。
                    hadPolice = pc.isPoliceIncoming;
                    hadElectrician = pc.isElectricianIncoming;
                    pc.isPoliceIncoming = false;
                    pc.isElectricianIncoming = false;
                    forced = true;
                }

                SaveController.Save();
            }
            catch (Exception e)
            {
                ShowMessage(tag + "存档失败：" + e.GetType().Name, true, 5f);
                Log.LogError(tag + "存档失败: " + e);
                return;
            }
            finally
            {
                if (forced && pc != null)
                {
                    pc.isPoliceIncoming = hadPolice;
                    pc.isElectricianIncoming = hadElectrician;
                }
            }

            nextAutoSave = Time.unscaledTime + AutoSaveIntervalSeconds;

            string detail = GameTimeText();
            string text = tag + "存档成功 ✓"
                + (detail.Length > 0 ? "   " + detail : string.Empty)
                + "   [" + sceneName + "]"
                + (forced ? "   （追捕中强制存档）" : string.Empty);
            ShowMessage(text, false, 3.5f);
            Log.LogInfo(text);
        }

        /// <summary>读取最近一次存档，走游戏自己的 Load Checkpoint 流程。</summary>
        internal void RequestLoad()
        {
            try
            {
                if (SaveController.currentProfileId < 0)
                {
                    ShowMessage("还没进入游戏存档，无法读取", true);
                    return;
                }

                LoadingController lc = LoadingController.instance;
                if (lc != null && lc.isLoading)
                {
                    ShowMessage("场景正在载入，稍后再试", true);
                    return;
                }

                ShowMessage("正在读取最近存档…", false, 3f);
                Log.LogInfo("手动读取检查点（等同暂停菜单的 Load Checkpoint）");
                SaveController.LoadLastCheckPoint();
            }
            catch (Exception e)
            {
                ShowMessage("读取失败：" + e.GetType().Name, true, 5f);
                Log.LogError("读取失败: " + e);
            }
        }

        /// <summary>逐项检查当前能不能存档，返回不能存档的原因。</summary>
        internal bool CanSaveNow(out string reason)
        {
            reason = null;
            try
            {
                if (SaveController.currentProfileId < 0)
                {
                    reason = "还没进入存档（主菜单 / 选择存档界面不能存档）";
                    return false;
                }

                string sceneName = SceneManager.GetActiveScene().name;
                if (sceneName == "mainmenu" || sceneName == "loading")
                {
                    reason = "当前场景不能存档（" + sceneName + "）";
                    return false;
                }

                if (SaveController.instance == null)
                {
                    reason = "存档系统还没准备好，稍等一秒再试";
                    return false;
                }

                PlayerController pc = PlayerController.instance;
                if (pc == null)
                {
                    reason = "玩家还没准备好，稍等一秒再试";
                    return false;
                }

                if (pc.ufpsController == null)
                {
                    reason = "现在取不到玩家位置（过场 / 切换场景中），稍后再试";
                    return false;
                }

                LoadingController lc = LoadingController.instance;
                if (lc != null && lc.isLoading)
                {
                    reason = "场景正在载入，稍后再试";
                    return false;
                }

                if (GameStatesController.state != GameStatesController.States.Playing)
                {
                    reason = "当前不是游戏进行状态（被捕 / 结算 / 选择存档）";
                    return false;
                }

                if (pc.isCutscene && (cfgAllowCutscene == null || !cfgAllowCutscene.Value))
                {
                    reason = "过场动画中不能存档";
                    return false;
                }

                if (cfgAllowMinigame == null || !cfgAllowMinigame.Value)
                {
                    MinigamesContainer mc = MinigamesContainer.instance;
                    if (mc != null && mc.currentMinigame != null)
                    {
                        reason = "小游戏进行中不能存档（可在配置里打开 AllowDuringMinigame）";
                        return false;
                    }
                }

                if ((pc.isPoliceIncoming || pc.isElectricianIncoming) && (cfgAllowChase == null || !cfgAllowChase.Value))
                {
                    reason = "警察 / 电工正在赶来，先脱离追捕（或在配置里打开 AllowDuringPoliceChase）";
                    return false;
                }

                return true;
            }
            catch (Exception e)
            {
                Log.LogError("存档前的状态检查出错: " + e);
                reason = "状态检查出错（详见 BepInEx 日志）";
                return false;
            }
        }

        // ================= 屏幕提示 =================

        private void OnGUI()
        {
            if (cfgShowMessages != null && !cfgShowMessages.Value)
            {
                return;
            }

            Matrix4x4 oldMatrix = GUI.matrix;
            try
            {
                if (uiFont == null)
                {
                    uiFont = CreateCjkFont();
                }

                if (toastStyle == null)
                {
                    toastStyle = new GUIStyle(GUI.skin.box);
                    toastStyle.alignment = TextAnchor.MiddleCenter;
                    toastStyle.fontSize = 22;
                    toastStyle.fontStyle = FontStyle.Bold;
                    toastStyle.wordWrap = false;
                    toastStyle.padding = new RectOffset(20, 20, 10, 10);
                    if (uiFont != null)
                    {
                        toastStyle.font = uiFont;
                    }
                }

                float scale = Mathf.Max(1f, Screen.height / 1080f);
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                DrawToast(Screen.width / scale);
            }
            catch (Exception e)
            {
                msg = string.Empty;
                Log.LogError("绘制提示时出错: " + e);
            }
            finally
            {
                GUI.matrix = oldMatrix;
            }
        }

        private void DrawToast(float viewWidth)
        {
            if (string.IsNullOrEmpty(msg))
            {
                return;
            }

            if (Time.unscaledTime > msgUntil)
            {
                msg = string.Empty;
                return;
            }

            GUIContent content = new GUIContent(msg);
            Vector2 size = toastStyle.CalcSize(content);
            float width = Mathf.Min(size.x, viewWidth - 60f);
            float height = Mathf.Max(size.y, 42f);
            Rect rect = new Rect((viewWidth - width) * 0.5f, 96f, width, height);

            Color original = toastStyle.normal.textColor;
            toastStyle.normal.textColor = msgIsError ? new Color(1f, 0.62f, 0.5f) : new Color(0.75f, 1f, 0.78f);
            GUI.Box(rect, content, toastStyle);
            toastStyle.normal.textColor = original;
        }

        internal void ShowMessage(string text, bool isError)
        {
            ShowMessage(text, isError, 0f);
        }

        internal void ShowMessage(string text, bool isError, float seconds)
        {
            msg = text ?? string.Empty;
            msgIsError = isError;
            if (seconds <= 0f)
            {
                seconds = cfgMessageSeconds != null ? Mathf.Clamp(cfgMessageSeconds.Value, 0.5f, 30f) : 2.5f;
            }

            msgUntil = Time.unscaledTime + seconds;
        }

        private static Font CreateCjkFont()
        {
            try
            {
                Font font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" }, 22);
                if (font != null)
                {
                    return font;
                }
            }
            catch
            {
                // 继续尝试下面的
            }

            try
            {
                return Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);
            }
            catch
            {
                return null;
            }
        }

        // ================= 小工具 =================

        private static string GameTimeText()
        {
            try
            {
                int hours = Mathf.Clamp(WeatherController.hours, 0, 23);
                int minutes = Mathf.Clamp(WeatherController.minutes, 0, 59);
                return "游戏内 " + hours.ToString("00") + ":" + minutes.ToString("00");
            }
            catch
            {
                return string.Empty;
            }
        }

        private string DescribeLoad()
        {
            try
            {
                if (cfgLoadKey == null)
                {
                    return "未配置";
                }

                KeyboardShortcut sc = cfgLoadKey.Value;
                return sc.MainKey == KeyCode.None ? "None（禁用）" : sc.Serialize();
            }
            catch
            {
                return "?";
            }
        }

        private static string On(ConfigEntry<bool> entry)
        {
            return (entry != null && entry.Value) ? "开" : "关";
        }

        private static string SafePersistentDataPath()
        {
            try
            {
                return Application.persistentDataPath;
            }
            catch
            {
                return "?";
            }
        }

        // ================= Harmony 补丁 =================

        /// <summary>
        /// SaveController.Save() 的最后一步是 SaveHud.ShowIcon()，
        /// 而 SaveHud.instance 用 FindObjectOfType 找对象，某些场景里没有这个 HUD 就会抛空引用。
        /// 存档数据那时已经写完，但异常会让调用方以为失败，这里直接跳过。
        /// </summary>
        [HarmonyPatch(typeof(SaveHud), nameof(SaveHud.ShowIcon))]
        internal static class SaveHudShowIconPatch
        {
            private static bool Prefix()
            {
                try
                {
                    return SaveHud.instance != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>暂停菜单点“更换存档 / 返回主菜单”前先存档。</summary>
        [HarmonyPatch(typeof(OptionsCanvasWindow), nameof(OptionsCanvasWindow.OnChangeProfile))]
        internal static class ChangeProfilePatch
        {
            private static void Prefix()
            {
                SaveBeforeExit("退出前");
            }
        }

        /// <summary>暂停菜单点“退出游戏”前先存档。</summary>
        [HarmonyPatch(typeof(OptionsCanvasWindow), nameof(OptionsCanvasWindow.OnExit))]
        internal static class ExitGamePatch
        {
            private static void Prefix()
            {
                SaveBeforeExit("退出前");
            }
        }

        private static void SaveBeforeExit(string tag)
        {
            try
            {
                if (Instance == null || Instance.cfgSaveOnExit == null || !Instance.cfgSaveOnExit.Value)
                {
                    return;
                }

                Instance.RequestSave(tag);
            }
            catch (Exception e)
            {
                if (Log != null)
                {
                    Log.LogError("退出前存档失败: " + e);
                }
            }
        }
    }
}
