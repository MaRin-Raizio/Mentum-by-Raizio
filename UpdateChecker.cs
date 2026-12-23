using System;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace MentumLauncher
{
    public static class UpdateChecker
    {
        private const string GitHubApiUrl =
            "https://api.github.com/repos/MaRin-Raizio/Mentum-by-Raizio/releases/latest";

        private static readonly HttpClient _client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

        public static string GetInformationalVersion()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var attr = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();

                if (attr != null && !string.IsNullOrWhiteSpace(attr.InformationalVersion))
                {
                    return attr.InformationalVersion.Split('+')[0];
                }

                return assembly.GetName().Version?.ToString(3) ?? "2.6.0";
            }
            catch
            {
                return "2.6.0";
            }
        }

        public static async Task CheckForUpdatesAsync(Window owner, bool silent = false)
        {
            try
            {
                _client.DefaultRequestHeaders.UserAgent.Clear();
                _client.DefaultRequestHeaders.UserAgent.ParseAdd($"MentumLauncher/{GetInformationalVersion()}");

                using var response = await _client.GetAsync(GitHubApiUrl);
                if (!response.IsSuccessStatusCode) return;

                string json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (!root.TryGetProperty("tag_name", out var tagEl)) return;
                string tagName = tagEl.GetString() ?? "";
                string versionStr = tagName.TrimStart('v', 'V');

                string htmlUrl = root.TryGetProperty("html_url", out var urlEl)
                    ? urlEl.GetString() ?? ""
                    : "https://github.com/MaRin-Raizio/Mentum-by-Raizio/releases";

                if (!Version.TryParse(versionStr, out var latestVersion)) return;

                string currentVersionStr = GetInformationalVersion();
                if (!Version.TryParse(currentVersionStr, out var currentVersion))
                    currentVersion = new Version(0, 0, 0);

                await SaveLastCheckAsync();

                int comparison = latestVersion.CompareTo(currentVersion);

                if (comparison == 0)
                {
                    // ═══ 1. Versión exacta (Estás al día) ═══
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        VentanaMensaje.Mostrar(
                            "Mentum — La luz compartida",
                            "El pulso de Mentum late en armonía con tu equipo.\n\n" +
                            $"Tienes la última versión estable (v{currentVersionStr}).\n\n" +
                            "La chispa que llevas es la misma que ilumina a la comunidad. " +
                            "Gracias por ser parte de este viaje donde cada paso fortalece el futuro que soñamos.",
                            MensajeTipo.Exito);
                    });
                }
                else if (comparison < 0)
                {
                    // ═══ 2. Versión de desarrollo (Tu versión es más nueva) ═══
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        VentanaMensaje.Mostrar(
                            "Mentum — Forjando el futuro",
                            "La forja sigue viva y tú estás un paso adelante.\n\n" +
                            $"Estás usando una versión de desarrollo (v{currentVersionStr}).\n" +
                            $"La última versión publicada es la v{versionStr}.\n\n" +
                            "Gracias por formar parte de esta forja invisible. " +
                            "Tu prueba y tu paciencia son el fuego que hace posible lo que pronto verá la luz.",
                            MensajeTipo.Info);
                    });
                }
                else
                {
                    // ═══ 3. Actualización disponible (GitHub es más nuevo) ═══
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        var confirm = new VentanaMensaje(
                            titulo: "Mentum — Un nuevo horizonte",
                            mensaje:
                                "Hay un nuevo capítulo esperando por ti.\n\n" +
                                $"Tu versión actual: v{currentVersionStr}\n" +
                                $"Nueva versión: v{versionStr}\n\n" +
                                "La forja continúa y el pulso sigue latiendo. " +
                                "Este viaje aún tiene más luz que compartir. " +
                                "¿Deseas abrir la página de descarga en GitHub?",
                            tipo: MensajeTipo.Info,
                            mostrarCancelar: true);
                        confirm.Owner = owner;
                        confirm.ShowDialog();

                        if (confirm.Confirmado && !string.IsNullOrWhiteSpace(htmlUrl))
                        {
                            try
                            {
                                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = htmlUrl,
                                    UseShellExecute = true
                                });
                            }
                            catch { }
                        }
                    });
                }
            }
            catch
            {
                // Silencioso ante errores de red para no molestar al usuario.
            }
        }

        private static async Task<bool> ShouldCheckAsync()
        {
            try
            {
                string path = GetCachePath();
                if (!System.IO.File.Exists(path)) return true;
                string content = await System.IO.File.ReadAllTextAsync(path);
                if (DateTime.TryParse(content, out var last))
                    return DateTime.Now - last > CacheDuration;
            }
            catch { }
            return true;
        }

        private static async Task SaveLastCheckAsync()
        {
            try
            {
                string path = GetCachePath();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                await System.IO.File.WriteAllTextAsync(path, DateTime.Now.ToString("o"));
            }
            catch { }
        }

        private static string GetCachePath() =>
            System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Mentum", "update-cache.txt");
    }
}