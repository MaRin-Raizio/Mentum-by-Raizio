using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace MentumLauncher
{
    /// <summary>
    /// Crea puntos de restauración del sistema antes de operaciones críticas.
    /// Se puede desactivar globalmente desde el registro:
    ///   HKCU\SOFTWARE\MentumLauncher\CreateRestorePoints = "0"
    /// </summary>
    public static class RestorePointManager
    {
        private const string RegPath = @"SOFTWARE\MentumLauncher";
        private const string RegValue = "CreateRestorePoints";

        // Si no existe la clave, por defecto está activado.
        public static bool Enabled
        {
            get
            {
                try
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath);
                    var val = key?.GetValue(RegValue)?.ToString();
                    return val != "0";
                }
                catch { return true; }
            }
        }

        /// <summary>
        /// Verifica si la Protección del sistema está activa en al menos una unidad.
        /// Es un requisito para poder crear puntos de restauración.
        /// </summary>
        public static async Task<bool> IsSystemProtectionEnabledAsync()
        {
            try
            {
                string script =
                    "$found = $false; " +
                    "try { " +
                    "  $drives = Get-CimInstance -ClassName Win32_ShadowStorage -ErrorAction Stop; " +
                    "  if ($drives) { $found = $true } " +
                    "} catch { } " +
                    "if (-not $found) { " +
                    "  try { " +
                    "    $cfg = Get-CimInstance -Namespace 'root/default' -ClassName SystemRestore -ErrorAction Stop; " +
                    "    if ($cfg) { $found = $true } " +
                    "  } catch { } " +
                    "} " +
                    "if ($found) { Write-Output 'ENABLED' } else { Write-Output 'DISABLED' }";

                var (ok, output, _) = await RunPowerShell(script);
                return ok && output.IndexOf("ENABLED", StringComparison.OrdinalIgnoreCase) >= 0
                        && output.IndexOf("DISABLED", StringComparison.OrdinalIgnoreCase) < 0;
            }
            catch { return false; }
        }

        /// <summary>
        /// Intenta activar la Protección del sistema en C:.
        /// Devuelve true si terminó sin errores (puede requerir reinicio para
        /// que el servicio SR empiece a crear puntos).
        /// </summary>
        public static async Task<bool> EnableSystemProtectionAsync()
        {
            try
            {
                string script =
                    "try { " +
                    "  Enable-ComputerRestore -Drive 'C:\\' -ErrorAction Stop; " +
                    "  Write-Output 'SUCCESS' " +
                    "} catch { " +
                    "  Write-Output ('FAIL: ' + $_.Exception.Message) " +
                    "}";

                var (ok, output, _) = await RunPowerShell(script);
                return ok && output.IndexOf("SUCCESS", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        /// <summary>
        /// Crea un punto de restauración con la descripción dada.
        /// Windows limita la frecuencia por defecto a 1 cada 24 h si no se
        /// cambia el registro; si falla por esa razón, devolvemos false.
        /// </summary>
        public static async Task<bool> CreateAsync(string description)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(description))
                    description = "Mentum — operación del sistema";

                string safeDesc = description.Replace("'", "''");

                string script =
                    "$ErrorActionPreference = 'Stop'; " +
                    "try { " +
                    $"  Checkpoint-Computer -Description '{safeDesc}' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop; " +
                    "  Write-Output 'SUCCESS' " +
                    "} catch { " +
                    "  Write-Output ('FAIL: ' + $_.Exception.Message) " +
                    "}";

                var (ok, output, error) = await RunPowerShell(script);
                return ok && output.IndexOf("SUCCESS", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        // ── Helper autocontenido de PowerShell ──
        private static async Task<(bool ok, string output, string error)> RunPowerShell(string script)
        {
            Process? process = null;
            try
            {
                string encoded = Convert.ToBase64String(
                    Encoding.Unicode.GetBytes(script));

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -EncodedCommand " + encoded,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };

                process.Start();
                string output = await process.StandardOutput.ReadToEndAsync();
                string error = await process.StandardError.ReadToEndAsync();
                await Task.Run(() => process.WaitForExit());

                return (process.ExitCode == 0, output, error);
            }
            catch (Exception ex)
            {
                return (false, "", ex.Message);
            }
        }
    }
}