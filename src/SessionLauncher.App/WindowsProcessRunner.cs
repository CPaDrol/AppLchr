using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Security;
using SessionLauncher.Core;

namespace SessionLauncher.App;

public sealed class WindowsProcessRunner : IProcessRunner
{
    private const int KillTimeoutMs = 10000;

    public ProcessLaunchResult Start(AppEntry app)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(app.ExecutablePath))
            {
                return new ProcessLaunchResult(null, "Chemin de l'exécutable vide.");
            }

            if (!File.Exists(app.ExecutablePath))
            {
                return new ProcessLaunchResult(null, "Fichier introuvable : " + app.ExecutablePath);
            }

            var startInfo = new ProcessStartInfo(app.ExecutablePath)
            {
                UseShellExecute = true,
                WindowStyle = app.LaunchInBackground ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal,
            };

            if (!string.IsNullOrWhiteSpace(app.Arguments))
            {
                startInfo.Arguments = app.Arguments;
            }

            if (!string.IsNullOrWhiteSpace(app.WorkingDirectory) && Directory.Exists(app.WorkingDirectory))
            {
                startInfo.WorkingDirectory = app.WorkingDirectory;
            }

            var process = Process.Start(startInfo);
            if (process is null)
            {
                return new ProcessLaunchResult(null, "Le système n'a pas retourné de processus.");
            }

            return new ProcessLaunchResult(process.Id, null);
        }
        catch (Win32Exception ex)
        {
            return new ProcessLaunchResult(null, ex.Message);
        }
        catch (IOException ex)
        {
            return new ProcessLaunchResult(null, ex.Message);
        }
        catch (SecurityException ex)
        {
            return new ProcessLaunchResult(null, ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return new ProcessLaunchResult(null, ex.Message);
        }
    }

    public IReadOnlyList<ProcessInfo> GetRunningProcesses()
    {
        var processes = new List<ProcessInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name FROM Win32_Process");
            foreach (var instance in searcher.Get())
            {
                using var managementObject = (ManagementObject)instance;
                processes.Add(new ProcessInfo(
                    Convert.ToInt32(managementObject["ProcessId"]),
                    Convert.ToInt32(managementObject["ParentProcessId"]),
                    Convert.ToString(managementObject["Name"]) ?? string.Empty));
            }
        }
        catch (ManagementException)
        {
        }

        return processes;
    }

    public bool KillTree(int processId)
    {
        try
        {
            var startInfo = new ProcessStartInfo("taskkill", $"/PID {processId} /T /F")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using var taskkill = Process.Start(startInfo);
            if (taskkill is not null)
            {
                taskkill.WaitForExit(KillTimeoutMs);
                if (taskkill.HasExited && taskkill.ExitCode == 0)
                {
                    return true;
                }
            }
        }
        catch (Win32Exception)
        {
        }
        catch (InvalidOperationException)
        {
        }

        try
        {
            using var fallback = Process.GetProcessById(processId);
            fallback.Kill(entireProcessTree: true);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    public bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }
}
