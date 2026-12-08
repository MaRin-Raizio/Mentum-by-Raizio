using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace MentumLauncher
{
    /// <summary>
    /// Notificaciones toast nativas de Windows 10/11.
    /// Usa PowerShell como puente para no añadir dependencias NuGet ni
    /// tocar el TargetFramework. Registra un AppUserModelId propio la primera
    /// vez para que el toast aparezca con el nombre de Mentum.
    /// </summary>
    public static class ToastNotifier
    {
        private const string AppId = "Mentum.Launcher";

        /// <summary>
        /// Registra el AppId en HKCU la primera vez. Sin este registro el
        /// toast puede no mostrarse en algunas instalaciones de Windows.
        /// </summary>
        public static void RegisterAppIdOnce()
        {
            try
            {
                string regPath = $@"SOFTWARE\Classes\AppUserModelId\{AppId}";
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(regPath);
                if (key == null) return;

                if (key.GetValue("DisplayName") == null)
                {
                    key.SetValue("DisplayName", "Mentum Launcher");
                    key.SetValue("ShowInSettings", 1, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { /* no es crítico */ }
        }

        /// <summary>
        /// Muestra un toast. Fire-and-forget seguro: nunca lanza excepción
        /// al llamador, devuelve false si no se pudo mostrar.
        /// </summary>
        public static async Task<bool> ShowAsync(string title, string message)
        {
            try
            {
                string safeTitle = EscapeXml(title);
                string safeMessage = EscapeXml(message);

                string script = $@"
$ErrorActionPreference = 'Stop'
try {{
    [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
    [Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] | Out-Null

    $xml = @'
<toast activationType='foreground' launch='' duration='short'>
    <visual>
        <binding template='ToastGeneric'>
            <text>{safeTitle}</text>
            <text>{safeMessage}</text>
        </binding>
    </visual>
</toast>
'@

    $doc = New-Object Windows.Data.Xml.Dom.XmlDocument
    $doc.LoadXml($xml)
    $toast = New-Object Windows.UI.Notifications.ToastNotification $doc
    [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{AppId}').Show($toast)
    Write-Output 'OK'
}} catch {{
    Write-Output ('FAIL: ' + $_.Exception.Message)
}}
";

                string encoded = Convert.ToBase64String(
                    Encoding.Unicode.GetBytes(script));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var process = Process.Start(psi);
                if (process == null) return false;

                string output = await process.StandardOutput.ReadToEndAsync();
                await Task.Run(() => process.WaitForExit());

                return output.IndexOf("OK", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }

        // Escapa caracteres especiales de XML para no romper el template.
        private static string EscapeXml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }
    }
}