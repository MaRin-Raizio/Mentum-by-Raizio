using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace MentumLauncher
{
    public partial class App : Application
    {
        // ══ Manejo global de errores ══
        // Antes, un error no controlado cerraba Mentum sin decir nada. Ahora se
        // guarda el detalle en %AppData%\Mentum\crash.log y se muestra un aviso.
        // Nada se envía por internet: el archivo se queda en el equipo.

        private int _uiErrorCount;
        private DateTime _uiErrorWindowStart = DateTime.MinValue;
        private static bool _fatalReported;

        protected override async void OnStartup(StartupEventArgs e)
        {
            // Se registran primero para cubrir también errores durante el arranque.
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            base.OnStartup(e);

            // Cargar tema guardado antes de mostrar cualquier ventana
            ThemeManager.Apply(ThemeManager.LoadSavedTheme());

            // Higiene: borrar crash logs con más de 30 días
            CleanOldCrashLogs();

            MainWindow mainWindow = new MainWindow();
            mainWindow.Show();

            // Solo para comprobar que el manejador funciona: Mentum.exe --probar-error
            if (e.Args.Contains("--probar-error"))
                throw new InvalidOperationException("Prueba del manejador de errores de Mentum (--probar-error).");

            await UpdateChecker.CheckForUpdatesAsync(mainWindow);
        }

        // Errores del hilo de la interfaz (botones, ventanas, eventos).
        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            // Si el mismo error se repite en bucle, se trata como grave para no
            // llenar la pantalla de avisos.
            var now = DateTime.Now;
            if ((now - _uiErrorWindowStart).TotalSeconds > 10)
            {
                _uiErrorWindowStart = now;
                _uiErrorCount = 0;
            }
            _uiErrorCount++;
            bool fatal = _uiErrorCount > 3;

            string? path = WriteCrashLog(e.Exception, "Interfaz (hilo principal)");

            // La mayoría de errores de botones son recuperables: Mentum sigue abierto.
            e.Handled = true;

            ShowCrashMessage(e.Exception, path, fatal);

            // Environment.Exit evita que se muestre el mensaje de despedida
            // normal después de un error grave.
            if (fatal)
                Environment.Exit(1);
        }

        // Errores en otros hilos: normalmente el proceso va a terminar de todos modos.
        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (_fatalReported) return;
            _fatalReported = true;

            var ex = e.ExceptionObject as Exception;
            string? path = WriteCrashLog(ex, "Hilo secundario (error no controlado)");

            // Este evento puede dispararse fuera del hilo de la interfaz, así que se
            // usa el MessageBox del sistema en lugar de una ventana WPF.
            try
            {
                MessageBox.Show(
                    BuildMessage(ex, path, true),
                    "Mentum — Error grave",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch { }
        }

        // Tareas en segundo plano cuyo error nadie recogió. No cierran la
        // aplicación y a menudo son inofensivas: solo se registran, sin avisos.
        private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            WriteCrashLog(e.Exception, "Tarea en segundo plano (sin observar)");
            e.SetObserved();
        }

        private static string BuildMessage(Exception? ex, string? logPath, bool fatal)
        {
            string resumen = ex?.Message ?? "error desconocido";
            if (resumen.Length > 300)
                resumen = resumen.Substring(0, 300) + "...";

            string detalle = logPath != null
                ? "El detalle completo se guardó en:\n" + logPath
                : "No se pudo guardar el detalle en un archivo.";

            string intro = fatal
                ? "Mentum encontró un error grave y tiene que cerrarse."
                : "Algo no salió como se esperaba, pero Mentum puede seguir funcionando.";

            return intro + "\n\n" + resumen + "\n\n" + detalle +
                   "\n\nSi quieres reportarlo, puedes compartir ese archivo con MaRin Raizio.";
        }

        private static void ShowCrashMessage(Exception? ex, string? logPath, bool fatal)
        {
            string mensaje = BuildMessage(ex, logPath, fatal);
            try
            {
                var ventana = new VentanaMensaje("Mentum — Algo salió mal", mensaje, MensajeTipo.Error, false);
                var owner = GetOwnerWindow();
                if (owner != null)
                    ventana.Owner = owner;
                ventana.ShowDialog();
            }
            catch
            {
                // Si ni siquiera el aviso propio se puede mostrar, se usa el del sistema.
                try
                {
                    MessageBox.Show(mensaje, "Mentum — Algo salió mal", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
            }
        }

        // Solo se usa como dueña una ventana que ya se haya mostrado: asignar
        // Owner a una ventana sin mostrar lanza una excepción.
        private static Window? GetOwnerWindow()
        {
            try
            {
                var active = Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
                if (active != null) return active;

                var main = Current?.MainWindow;
                return (main != null && main.IsVisible) ? main : null;
            }
            catch
            {
                return null;
            }
        }

        // Escribe el error en %AppData%\Mentum\crash.log y devuelve la ruta
        // (o null si no se pudo escribir).
        private static string? WriteCrashLog(Exception? ex, string origen)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mentum");
                Directory.CreateDirectory(dir);

                string path = Path.Combine(dir, "crash.log");
                string oldPath = Path.Combine(dir, "crash.old.log");

                // Para que el archivo no crezca sin límite, al pasar de 512 KB
                // el anterior se conserva como crash.old.log y se empieza uno nuevo.
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                {
                    File.Copy(path, oldPath, true);
                    File.Delete(path);
                }

                var sb = new StringBuilder();
                sb.AppendLine("==================================================");
                sb.AppendLine("Fecha:    " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("Mentum:   " + UpdateChecker.GetInformationalVersion());
                sb.AppendLine("Windows:  " + RuntimeInformation.OSDescription + " (" + RuntimeInformation.OSArchitecture + ")");
                sb.AppendLine(".NET:     " + Environment.Version);
                sb.AppendLine("Origen:   " + origen);
                sb.AppendLine("Nota:     este archivo puede contener rutas de tu equipo (por ejemplo, tu nombre de usuario de Windows). Revísalo antes de compartirlo.");
                sb.AppendLine();
                sb.AppendLine(ex != null ? ex.ToString() : "(sin detalle de la excepción)");
                sb.AppendLine();

                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                return path;
            }
            catch
            {
                return null;
            }
        }

        // Limpia crash logs con más de 30 días para no llenar el AppData del usuario.
        // Solo afecta a archivos que empiecen por "crash" y terminen en ".log"
        // (crash.log, crash.old.log y cualquier variante futura). No toca
        // update-cache.txt ni ningún otro archivo de Mentum.
        private static void CleanOldCrashLogs()
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mentum");
                if (!Directory.Exists(dir)) return;

                var cutoff = DateTime.Now.AddDays(-30);

                foreach (var f in Directory.GetFiles(dir, "crash*.log"))
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        if (fi.LastWriteTime < cutoff)
                            fi.Delete();
                    }
                    catch { }
                }
            }
            catch { }
        }
    }
}