using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Sakura.Application;

namespace Sakura.Studio
{
    // A per-user logon trigger can run before Explorer processes Startup.
    // No password, elevation, service account or machine-wide changes.
    static class SignIn
    {
        static readonly string User = WindowsIdentity.GetCurrent().User.Value;
        static readonly string Name = "Sakura Wallpaper - " + User;
        static string ProgramPath { get { return Path.Combine(Install.Home,"Sakura.exe"); } }

        static dynamic Service()
        {
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
            service.Connect();
            return service;
        }

        static dynamic Find(dynamic folder)
        {
            try { return folder.GetTask(Name); }
            catch (FileNotFoundException) { return null; }
            catch (COMException e) { if ((e.ErrorCode & 0xffff)==2) return null; throw; }
        }

        static bool Owned(dynamic task)
        {
            if (task==null) return false;
            return Matches(task.Definition.Actions);
        }

        static bool Matches(dynamic actions)
        {
            return actions.Count==1 && actions.Item(1).Type==0 &&
                string.Equals((string)actions.Item(1).Path,ProgramPath,StringComparison.OrdinalIgnoreCase) &&
                actions.Item(1).Arguments=="--login";
        }

        // If the user disabled an old shortcut in Windows, leave it alone.
        public static bool ShortcutEnabled(string file)
        {
            if (!File.Exists(file)) return false;
            using (var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"))
            {
                var state=key==null ? null : key.GetValue(Path.GetFileName(file)) as byte[];
                return state==null || state.Length==0 || (state[0]&1)==0;
            }
        }

        public static bool Enabled()
        {
            try
            {
                dynamic task=Find(Service().GetFolder(@"\"));
                return Owned(task) && task.Enabled;
            }
            catch (COMException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static void Remove()
        {
            dynamic folder;
            try { folder=Service().GetFolder(@"\"); }
            catch (COMException) { return; }
            catch (UnauthorizedAccessException) { return; }
            dynamic task=Find(folder);
            if (Owned(task)) folder.DeleteTask(Name,0);
        }

        public static bool TryRegister(bool validateOnly)
        {
            try
            {
                dynamic service=Service();
                dynamic folder=service.GetFolder(@"\");
                dynamic current=validateOnly ? null : Find(folder);
                if (current!=null && !Owned(current)) return false;
                dynamic task=service.NewTask(0);
                task.RegistrationInfo.Description="Sakura Wallpaper";
                task.Principal.UserId=User;
                task.Principal.LogonType=3; // TASK_LOGON_INTERACTIVE_TOKEN
                task.Principal.RunLevel=0;
                task.Settings.MultipleInstances=2;
                task.Settings.DisallowStartIfOnBatteries=false;
                task.Settings.StopIfGoingOnBatteries=false;
                task.Settings.ExecutionTimeLimit="PT0S";
                dynamic trigger=task.Triggers.Create(9); // TASK_TRIGGER_LOGON
                trigger.UserId=User;
                dynamic action=task.Actions.Create(0);
                action.Path=ProgramPath;
                action.Arguments="--login";
                action.WorkingDirectory=Install.Home;
                if (!Matches(task.Actions)) throw new InvalidDataException(Ui.Shortcut);
                // Validation parses XML without registering a task.
                folder.RegisterTaskDefinition(validateOnly ? "Sakura-Validation" : Name,
                    task,validateOnly ? 1 : current==null ? 2 : 4,User,null,3);
                return true;
            }
            catch (COMException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
