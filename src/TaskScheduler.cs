using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace SunTheme
{
    /// <summary>
    /// Writes / removes persistent tasks in Windows Task Scheduler through its built-in COM API.
    /// Only two small per-user tasks ever exist: one for the solar schedule and one for a custom
    /// time window. Tasks run as the current user with the least-privileged interactive token,
    /// so no administrator rights or stored password are needed.
    /// </summary>
    internal sealed class SunThemeScheduler
    {
        public readonly string UserName;
        public readonly string UserSid;
        public readonly string SolarTaskName;
        public readonly string CustomTaskName;
        public readonly string AmbientTaskName;

        public bool SolarExists { get; private set; }
        public bool CustomExists { get; private set; }
        public bool AmbientExists { get; private set; }
        public bool AnyInstalled { get { return SolarExists || CustomExists || AmbientExists; } }

        public SunThemeScheduler() : this(null) { }

        public SunThemeScheduler(string taskSuffixOverride)
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                UserName = identity.Name;
                UserSid = identity.User != null ? identity.User.Value : UserName;
            }
            string suffix = string.IsNullOrEmpty(taskSuffixOverride) ? UserSid : taskSuffixOverride;
            suffix = SanitizeTaskPart(suffix);
            SolarTaskName = "SunTheme.Solar." + suffix;
            CustomTaskName = "SunTheme.Custom." + suffix;
            AmbientTaskName = "SunTheme.Ambient." + suffix;
            Refresh();
        }

        private static string SanitizeTaskPart(string value)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in value)
            {
                if (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.') sb.Append(ch);
                else sb.Append('_');
            }
            return sb.ToString();
        }

        private static dynamic NewService()
        {
            Type type = Type.GetTypeFromProgID("Schedule.Service");
            if (type == null) throw new InvalidOperationException("找不到 Windows 任务计划程序服务。");
            dynamic service = Activator.CreateInstance(type);
            service.Connect();
            return service;
        }

        private static dynamic RootFolder(dynamic service)
        {
            return service.GetFolder("\\");
        }

        public void Refresh()
        {
            SolarExists = TaskExists(SolarTaskName);
            CustomExists = TaskExists(CustomTaskName);
            AmbientExists = TaskExists(AmbientTaskName);
        }

        private static bool TaskExists(string name)
        {
            try
            {
                dynamic service = NewService();
                dynamic folder = RootFolder(service);
                dynamic task = folder.GetTask(name);
                return task != null;
            }
            catch
            {
                return false;
            }
        }

        private void DeleteTaskNamed(string name)
        {
            try
            {
                dynamic service = NewService();
                dynamic folder = RootFolder(service);
                folder.DeleteTask(name, 0);
            }
            catch (Exception ex)
            {
                // A missing task surfaces as FileNotFoundException (HRESULT 0x80070002) rather than
                // COMException through the late-bound Task Scheduler API. Only a task that still
                // exists after the failed delete is treated as a real error.
                if (TaskExists(name))
                    throw new InvalidOperationException("无法移除系统任务 " + name + "。", ex);
            }
        }

        public void DeleteSolar()
        {
            DeleteTaskNamed(SolarTaskName);
            SolarExists = TaskExists(SolarTaskName);
            if (SolarExists) throw new InvalidOperationException("无法移除日出日落的系统任务。");
        }

        public void DeleteCustom()
        {
            DeleteTaskNamed(CustomTaskName);
            CustomExists = TaskExists(CustomTaskName);
            if (CustomExists) throw new InvalidOperationException("无法移除自定义时段的系统任务。");
        }

        public void DeleteAll()
        {
            DeleteSolar();
            DeleteCustom();
            DeleteAmbient();
        }

        private dynamic CreateBaseTask(dynamic service, string description)
        {
            dynamic def = service.NewTask(0);
            def.RegistrationInfo.Description = description;
            def.RegistrationInfo.Author = UserName;
            def.Principal.UserId = UserName;
            def.Principal.LogonType = 3;  // TASK_LOGON_INTERACTIVE_TOKEN
            def.Principal.RunLevel = 0;   // least privilege, never needs elevation
            def.Settings.Enabled = true;
            def.Settings.Hidden = false;
            def.Settings.StartWhenAvailable = true;
            def.Settings.DisallowStartIfOnBatteries = false;
            def.Settings.StopIfGoingOnBatteries = false;
            def.Settings.ExecutionTimeLimit = "PT2M";
            def.Settings.MultipleInstances = 2; // ignore a new instance while one is still running
            def.Settings.RestartCount = 3;
            def.Settings.RestartInterval = "PT1M";
            return def;
        }

        private void AddLogonTrigger(dynamic def)
        {
            dynamic logon = def.Triggers.Create(9); // TASK_TRIGGER_LOGON
            logon.UserId = UserName;
            logon.Enabled = true;
        }

        private static void AddAction(dynamic def, string runnerPath)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            dynamic action = def.Actions.Create(0); // TASK_ACTION_EXEC
            action.Path = powershell;
            action.Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + runnerPath + "\"";
            action.WorkingDirectory = Path.Combine(windows, "System32");
        }

        private void Register(dynamic service, dynamic def, string taskName)
        {
            dynamic folder = RootFolder(service);
            folder.RegisterTaskDefinition(taskName, def, 6 /* TASK_CREATE_OR_UPDATE */, UserName, null,
                3 /* TASK_LOGON_INTERACTIVE_TOKEN */, null);
        }

        private static void AddHostAction(dynamic def, string hostPath)
        {
            dynamic action = def.Actions.Create(0); // TASK_ACTION_EXEC
            action.Path = hostPath;
            action.Arguments = "--ambient";
            action.WorkingDirectory = Path.GetDirectoryName(hostPath);
        }

        private static string TaskTime(DateTime time)
        {
            return time.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public static DateTime NextOccurrence(int minutesFromMidnight, DateTime now)
        {
            DateTime candidate = now.Date.AddMinutes(minutesFromMidnight);
            if (candidate <= now) candidate = candidate.AddDays(1);
            return candidate;
        }

        /// <summary>Creates/updates the solar task, running at the given next sunrise or sunset (and at logon).</summary>
        public void RegisterSolar(string runnerPath, DateTime nextBoundary)
        {
            dynamic service = NewService();
            dynamic def = CreateBaseTask(service,
                "SunTheme：按当地日出日落自动切换 Windows 浅色/深色模式。可重新运行 SunTheme.exe 移除。");
            AddLogonTrigger(def);
            dynamic time = def.Triggers.Create(1); // TASK_TRIGGER_TIME
            time.StartBoundary = TaskTime(nextBoundary);
            time.Enabled = true;
            AddAction(def, runnerPath);
            Register(service, def, SolarTaskName);
            Refresh();
            if (!SolarExists) throw new InvalidOperationException("系统任务写入后未找到 Sunrise 任务。");
        }

        /// <summary>Creates/updates the daily custom-window task: at logon and at both daily boundary times.</summary>
        public void RegisterCustom(string runnerPath, int lightStartMinutes, int lightEndMinutes, DateTime now)
        {
            dynamic service = NewService();
            dynamic def = CreateBaseTask(service,
                "SunTheme：按用户自定义时段自动切换 Windows 浅色/深色模式。可重新运行 SunTheme.exe 移除。");
            AddLogonTrigger(def);
            AddDailyTrigger(def, NextOccurrence(lightStartMinutes, now));
            AddDailyTrigger(def, NextOccurrence(lightEndMinutes, now));
            AddAction(def, runnerPath);
            Register(service, def, CustomTaskName);
            Refresh();
            if (!CustomExists) throw new InvalidOperationException("系统任务写入后未找到自定义时段任务。");
        }

        private static void AddDailyTrigger(dynamic def, DateTime firstOccurrence)
        {
            dynamic trigger = def.Triggers.Create(2); // TASK_TRIGGER_DAILY
            trigger.StartBoundary = TaskTime(firstOccurrence);
            trigger.DaysInterval = 1;
            trigger.Enabled = true;
        }

        /// <summary>
        /// Creates/updates the per-user background adjuster task. It starts at sign-in, runs until
        /// the feature is turned off, and is removed together with the other SunTheme tasks.
        /// </summary>
        public void RegisterAmbient(string hostPath)
        {
            dynamic service = NewService();
            dynamic def = CreateBaseTask(service,
                "SunTheme：按当地日出日落调节所有显示器的亮度、对比度、Windows 夜览与浅色/深色主题。关闭该功能或重新运行 SunTheme.exe 可移除。");
            def.Settings.ExecutionTimeLimit = "PT0S";
            def.Settings.MultipleInstances = 2; // ignore a new instance while one is running
            def.Settings.RestartCount = 3;
            def.Settings.RestartInterval = "PT1M";
            AddLogonTrigger(def);
            AddHostAction(def, hostPath);
            Register(service, def, AmbientTaskName);
            Refresh();
            if (!AmbientExists) throw new InvalidOperationException("系统任务写入后未找到全显示器调节任务。");
        }

        public void DeleteAmbient()
        {
            DeleteTaskNamed(AmbientTaskName);
            AmbientExists = TaskExists(AmbientTaskName);
            if (AmbientExists) throw new InvalidOperationException("无法移除全显示器调节的系统任务。");
        }
    }
}
