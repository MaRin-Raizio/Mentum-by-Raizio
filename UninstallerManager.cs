using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MentumLauncher
{
	public class InstalledApp
	{
		public string Name { get; set; } = "";         // Nombre interno (ej. Microsoft.BingNews)
		public string DisplayName { get; set; } = "";  // Nombre bonito (ej. Noticias)
		public string Publisher { get; set; } = "";
		public string Version { get; set; } = "";
		public string UninstallString { get; set; } = "";
		public string QuietUninstallString { get; set; } = "";

		public bool IsUwp { get; set; }
		public string PackageFullName { get; set; } = "";

		public bool IsProtected { get; set; }
		public bool IsCaution { get; set; }
		public bool IsBloatware { get; set; }
	}

	public static class UninstallerManager
	{
		public static List<InstalledApp> GetWin32Programs()
		{
			// (Sin cambios, igual que antes)
			var apps = new List<InstalledApp>();
			string[] registryPaths = {
				@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
				@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
			};
			RegistryHive[] hives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };

			foreach (var hive in hives)
			{
				using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
				foreach (var path in registryPaths)
				{
					using var uninstallKey = baseKey.OpenSubKey(path);
					if (uninstallKey == null) continue;

					foreach (var subKeyName in uninstallKey.GetSubKeyNames())
					{
						using var appKey = uninstallKey.OpenSubKey(subKeyName);
						if (appKey == null) continue;

						string? displayName = appKey.GetValue("DisplayName")?.ToString();
						if (string.IsNullOrWhiteSpace(displayName)) continue;

						string? uninstallString = appKey.GetValue("UninstallString")?.ToString();
						if (string.IsNullOrWhiteSpace(uninstallString)) continue;

						var app = new InstalledApp
						{
							Name = displayName,
							DisplayName = displayName,
							Publisher = appKey.GetValue("Publisher")?.ToString() ?? "Desconocido",
							Version = appKey.GetValue("DisplayVersion")?.ToString() ?? "",
							UninstallString = uninstallString,
							QuietUninstallString = appKey.GetValue("QuietUninstallString")?.ToString() ?? "",
							IsUwp = false,
							IsProtected = BloatwareWhitelist.IsCritical(displayName),
							IsCaution = BloatwareWhitelist.IsCaution(displayName),
							IsBloatware = false // Win32 no suele ser bloatware de la Store
						};
						apps.Add(app);
					}
				}
			}
			return apps.GroupBy(a => new { a.Name, a.Version }).Select(g => g.First()).OrderBy(a => a.DisplayName).ToList();
		}

		public static async Task<List<InstalledApp>> GetUwpAppsAsync()
		{
			var apps = new List<InstalledApp>();
			string tempScript = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mentum_scan_uwp.ps1");

			// Usamos Get-StartApps para obtener los nombres amigables y los cruzamos con Get-AppxPackage
			string script = @"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = 'SilentlyContinue'

# 1. Obtener nombres amigables (DisplayName) del Menú Inicio
$startApps = @{}
Get-StartApps | ForEach-Object {
    if ($_.AppID) {
        $pfn = $_.AppID.Split('!')[0]
        if (-not $startApps.ContainsKey($pfn)) {
            $startApps[$pfn] = $_.Name
        }
    }
}

# 2. Obtener las apps instaladas
$apps = Get-AppxPackage | Where-Object { 
    -not $_.IsFramework -and 
    -not $_.IsResourcePackage
}

foreach ($app in $apps) {
    if ($app.Name) {
        $internalName = $app.Name
        $pfn = $app.PackageFamilyName
        
        # Buscar el nombre amigable, si no existe usar el interno
        $displayName = $startApps[$pfn]
        if ([string]::IsNullOrWhiteSpace($displayName)) { 
            $displayName = $internalName 
        }
        
        # Limpiar nombres tipo 436609B6.FortniteClient -> FortniteClient
        if ($displayName -match '^[A-F0-9]{8}\.(.*)') {
            $displayName = $matches[1]
        }

        $full = $app.PackageFullName
        $ver = $app.Version
        $pub = $app.PublisherDisplayName
        
        $displayName = $displayName -replace '\r|\n|\|', ''
        $internalName = $internalName -replace '\r|\n|\|', ''
        $full = $full -replace '\r|\n|\|', ''
        $ver = $ver -replace '\r|\n|\|', ''
        $pub = $pub -replace '\r|\n|\|', ''

        Write-Output ""$internalName|||$displayName|||$full|||$ver|||$pub""
    }
}
";

			try
			{
				System.IO.File.WriteAllText(tempScript, script, Encoding.UTF8);

				var psi = new ProcessStartInfo
				{
					FileName = "powershell.exe",
					Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"" + tempScript + "\"",
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					StandardOutputEncoding = Encoding.UTF8,
					StandardErrorEncoding = Encoding.UTF8
				};

				using var process = Process.Start(psi);
				if (process == null) return apps;

				string output = await process.StandardOutput.ReadToEndAsync();
				string error = await process.StandardError.ReadToEndAsync();
				await Task.Run(() => process.WaitForExit());

				if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
					throw new Exception($"PowerShell falló: {error}");

				if (string.IsNullOrWhiteSpace(output)) return apps;

				foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
				{
					var parts = line.Split(new[] { "|||" }, StringSplitOptions.None);
					if (parts.Length < 5) continue;

					string internalName = parts[0].Trim();
					string displayName = parts[1].Trim();
					string fullName = parts[2].Trim();
					string version = parts[3].Trim();
					string publisher = parts[4].Trim();

					if (string.IsNullOrWhiteSpace(internalName)) continue;

					var app = new InstalledApp
					{
						Name = internalName,
						DisplayName = string.IsNullOrWhiteSpace(displayName) ? internalName : displayName,
						PackageFullName = fullName,
						Version = version,
						Publisher = publisher,
						IsUwp = true,
						IsProtected = BloatwareWhitelist.IsCritical(internalName),
						IsCaution = BloatwareWhitelist.IsCaution(internalName),
						IsBloatware = BloatwareWhitelist.IsBloatware(internalName)
					};

					apps.Add(app);
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error obteniendo apps UWP: " + ex.Message);
			}
			finally
			{
				try { System.IO.File.Delete(tempScript); } catch { }
			}

			return apps.OrderBy(a => a.DisplayName).ToList();
		}

		public static async Task<bool> UninstallAsync(InstalledApp app)
		{
			if (app.IsProtected)
				throw new InvalidOperationException("Este paquete está protegido por el sistema y no se puede desinstalar.");

			if (app.IsUwp)
				return await UninstallUwpAsync(app.PackageFullName);
			else
				return await UninstallWin32Async(app.UninstallString, app.QuietUninstallString);
		}

		private static async Task<bool> UninstallUwpAsync(string packageFullName)
		{
			if (string.IsNullOrWhiteSpace(packageFullName)) return false;
			string script = $"Remove-AppxPackage -Package '{packageFullName}' -ErrorAction Stop";
			string tempScript = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mentum_remove_uwp.ps1");
			System.IO.File.WriteAllText(tempScript, script, Encoding.UTF8);

			var psi = new ProcessStartInfo
			{
				FileName = "powershell.exe",
				Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"" + tempScript + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardError = true
			};

			using var process = Process.Start(psi);
			if (process == null) return false;

			await Task.Run(() => process.WaitForExit());
			try { System.IO.File.Delete(tempScript); } catch { }
			return process.ExitCode == 0;
		}

		private static async Task<bool> UninstallWin32Async(string uninstallString, string quietString)
		{
			// (Sin cambios, igual que antes)
			string commandToRun = !string.IsNullOrWhiteSpace(quietString) ? quietString : uninstallString;
			if (string.IsNullOrWhiteSpace(commandToRun)) return false;

			try
			{
				if (commandToRun.Contains("msiexec", StringComparison.OrdinalIgnoreCase))
				{
					string guid = "";
					var match = System.Text.RegularExpressions.Regex.Match(commandToRun, @"\{[A-F0-9\-]{36}\}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
					if (match.Success) guid = match.Value;

					if (!string.IsNullOrEmpty(guid))
					{
						var psiMsi = new ProcessStartInfo
						{
							FileName = "msiexec.exe",
							Arguments = $"/x {guid} /qn /norestart",
							UseShellExecute = false,
							CreateNoWindow = true
						};
						using var procMsi = Process.Start(psiMsi);
						if (procMsi != null)
						{
							await Task.Run(() => procMsi.WaitForExit());
							return procMsi.ExitCode == 0;
						}
					}
				}

				var psi = new ProcessStartInfo
				{
					FileName = "cmd.exe",
					Arguments = $"/c \"{commandToRun}\"",
					UseShellExecute = false,
					CreateNoWindow = true
				};

				using var process = Process.Start(psi);
				if (process != null)
				{
					var timeoutTask = Task.Delay(60000);
					var exitTask = Task.Run(() => process.WaitForExit());

					var completedTask = await Task.WhenAny(exitTask, timeoutTask);
					if (completedTask == timeoutTask) return true;
					return process.ExitCode == 0;
				}
			}
			catch { return false; }
			return false;
		}
	}
}