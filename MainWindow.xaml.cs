using System;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace MentumLauncher
{
    public partial class MainWindow : Window
    {
        // ═══════════════════════════════════════════════════════════════
        //  Bloqueo de botones: TryBeginOperation() / EndOperation()
        //  envuelven el handler completo. RunCommand ya no toca el estado global.
        // ═══════════════════════════════════════════════════════════════

        private bool _operationInProgress = false;
        private int _lastExitCode = -1;
        private System.Threading.CancellationTokenSource? _cts = null;
        private System.Diagnostics.Stopwatch _stopwatch = new System.Diagnostics.Stopwatch();
        private System.Windows.Threading.DispatcherTimer _timerUI = new System.Windows.Threading.DispatcherTimer();
        private DateTime _lastOperationTime = DateTime.MinValue;
        private bool _restorePointCreatedThisSession = false;

        [DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [DllImport("psapi.dll")]
        static extern int EmptyWorkingSet(IntPtr hProcess);
        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        private const uint FLASHW_ALL = 3;
        private const uint FLASHW_TIMERNOFG = 12;

        private void FlashTaskbar()
        {
            var fwi = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)),
                hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle,
                dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG,
                uCount = 5,
                dwTimeout = 0
            };
            FlashWindowEx(ref fwi);
        }

        private void NotifyCompletion(bool success)
        {
            if (success) SystemSounds.Asterisk.Play();
            else SystemSounds.Exclamation.Play();

            if (this.WindowState == WindowState.Minimized)
                this.WindowState = WindowState.Normal;

            this.Activate();
            FlashTaskbar();

            _ = ToastNotifier.ShowAsync(
                success ? "✅ Mentum — Operación completada" : "⚠️ Mentum — Operación con errores",
                success ? "La operación terminó correctamente." : "Revisa el registro de acciones para más detalles.");
        }

        // ═══ CICLO DE VIDA DE OPERACIONES ═══

        private bool TryBeginOperation(bool allowCancel = true)
        {
            if (_operationInProgress)
            {
                AppendLog("⚠️ Ya hay una operación en ejecución. Espera a que termine.");
                return false;
            }
            _operationInProgress = true;
            _cts = new System.Threading.CancellationTokenSource();
            SetButtonsEnabled(false);
            BtnCancel.Visibility = allowCancel ? Visibility.Visible : Visibility.Collapsed;
            if (!_stopwatch.IsRunning)
            {
                _stopwatch.Restart();
                _timerUI.Start();
            }
            return true;
        }

        private void EndOperation()
        {
            _operationInProgress = false;
            try { _cts?.Dispose(); } catch { }
            _cts = null;
            SetButtonsEnabled(true);
            BtnCancel.Visibility = Visibility.Collapsed;
            _stopwatch.Stop();
            _timerUI.Stop();
            _lastOperationTime = DateTime.Now;
            TimerLabel.Text = $"  última: {_stopwatch.Elapsed:mm\\:ss}";
        }

        private async Task<bool> EnsureRestorePointAsync(string operation)
        {
            if (!RestorePointManager.Enabled)
            {
                AppendLog($"ℹ️ Puntos de restauración desactivados en ajustes (operación: {operation}).");
                return true;
            }

            if (_restorePointCreatedThisSession)
            {
                AppendLog($"ℹ️ Punto de restauración ya creado en esta sesión. Continuando: {operation}.");
                return true;
            }

            AppendLog($"💾 Creando punto de restauración antes de: {operation}...");
            bool ok = await RestorePointManager.CreateAsync($"Mentum — {operation}");

            if (ok)
            {
                _restorePointCreatedThisSession = true;
                AppendLog("✅ Punto de restauración creado.");
                return true;
            }

            AppendLog("⚠️ No se pudo crear el punto de restauración.");

            var confirm = new VentanaMensaje(
                titulo: "Punto de restauración no creado",
                mensaje:
                    $"No se pudo crear un punto de restauración antes de la operación:\n{operation}\n\n" +
                    "Esto ocurre si la Protección del sistema está desactivada en C:, " +
                    "o si Windows ya creó un punto en las últimas 24 horas.\n\n" +
                    "Si quieres activar la Protección del sistema, puedes hacerlo desde:\n" +
                    "Panel de control → Sistema → Protección del sistema.\n\n" +
                    "¿Deseas continuar sin punto de restauración?",
                tipo: MensajeTipo.Advertencia,
                mostrarCancelar: true);
            confirm.Owner = this;
            confirm.ShowDialog();

            if (!confirm.Confirmado)
            {
                AppendLog("⏹ Operación cancelada por el usuario (sin punto de restauración).");
                return false;
            }

            AppendLog("⚠️ Continuando sin punto de restauración.");
            return true;
        }

        private static readonly string[] RebootKeywords = {
            "restart", "reboot", "reinici", "se reiniciar",
            "next time the system starts", "next time windows starts",
            "programad", "scheduled", "schedule this volume"
        };

        private static bool ContainsRebootKeyword(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return RebootKeywords.Any(k => text.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public MainWindow()
        {
            InitializeComponent();
            this.Closing += MainWindow_Closing;

            Title = $"Mentum Launcher {UpdateChecker.GetInformationalVersion()}";
            UpdateThemeToggleUI();
            ToastNotifier.RegisterAppIdOnce();

            this.Loaded += async (s, e) =>
            {
                await UpdateChecker.CheckForUpdatesAsync(this, silent: true);
            };

            _timerUI.Interval = TimeSpan.FromSeconds(1);
            _timerUI.Tick += (s, e) =>
            {
                if (_stopwatch.IsRunning)
                    TimerLabel.Text = $"  {_stopwatch.Elapsed:mm\\:ss}";
            };
        }

        private void UpdateThemeToggleUI()
        {
            var current = ThemeManager.Current;
            var next = ThemeManager.NextTheme(current);

            string Label(ThemeKind k) => k switch
            {
                ThemeKind.Dark => "🌙 Oscuro",
                ThemeKind.Light => "☀ Claro",
                ThemeKind.Christmas => "🎄 Navideño",
                _ => ""
            };

            var nextKey = next switch
            {
                ThemeKind.Dark => "icon_moonDrawingImage",
                ThemeKind.Light => "icon_sunDrawingImage",
                ThemeKind.Christmas => "icon_christmasDrawingImage",
                _ => "icon_sunDrawingImage"
            };
            if (this.FindName("ImgThemeToggle") is Image themeImg &&
                this.TryFindResource(nextKey) is ImageSource nextImg)
            {
                themeImg.Source = nextImg;
            }

            BtnThemeToggle.ToolTip =
                $"Tema actual: {Label(current)} → siguiente: {Label(next)}";

            if (this.FindName("TxtVersionLine") is TextBlock versionLine)
                versionLine.Text = $"stable release · v{UpdateChecker.GetInformationalVersion()} · {Label(current)}";
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void Logo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/MaRin-Raizio/Mentum-by-Raizio",
                    UseShellExecute = true
                });
                AppendLog("🌐 Abriendo repositorio en GitHub...");
            }
            catch (Exception ex)
            {
                AppendLog("❌ No se pudo abrir el repositorio: " + ex.Message);
            }
        }

        // ═══ EJECUCIÓN DE COMANDOS ═══

        private async Task<bool> RunCommand(string cmd, string description)
        {
            if (_cts?.Token.IsCancellationRequested == true)
                return false;

            Process? process = null;
            try
            {
                AppendLog($"▶ Ejecutando: {cmd}");
                _lastExitCode = -1;

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/C " + cmd,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        RedirectStandardInput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };

                process.Start();

                try { await process.StandardInput.WriteLineAsync("Y"); }
                catch { }
                finally { try { process.StandardInput.Close(); } catch { } }

                string output = await process.StandardOutput.ReadToEndAsync();
                string error = await process.StandardError.ReadToEndAsync();

                await Task.Run(() =>
                {
                    while (!process.HasExited)
                    {
                        if (_cts?.Token.IsCancellationRequested == true)
                        {
                            try { process.Kill(entireProcessTree: true); } catch { }
                            break;
                        }
                        System.Threading.Thread.Sleep(200);
                    }
                });

                if (_cts?.Token.IsCancellationRequested == true)
                {
                    AppendLog("⏹ Operación cancelada por el usuario.");
                    return false;
                }

                int exitCode = process.ExitCode;
                _lastExitCode = exitCode;

                if (ContainsRebootKeyword(output) || ContainsRebootKeyword(error))
                {
                    AppendLog($"🔄 {description}: es posible que necesites reiniciar el equipo para que se aplique por completo.");
                }
                if (exitCode == 0)
                {
                    AppendLog($"✅ {description} ejecutado correctamente.");
                    return true;
                }
                else
                {
                    AppendLog($"❌ {description} devolvió un error (código {exitCode}).");
                    if (!string.IsNullOrWhiteSpace(error))
                        AppendLog("Detalles: " + error.Trim());
                    else if (!string.IsNullOrWhiteSpace(output))
                        AppendLog("Detalles: " + output.Trim());
                    return false;
                }
            }
            catch (Exception ex)
            {
                AppendLog($"❌ Error inesperado al ejecutar '{cmd}': {ex.Message}");
                return false;
            }
            finally
            {
                try { process?.Dispose(); } catch { }
            }
        }

        private async Task<bool> RunPowerShell(string script, string description)
        {
            if (_cts?.Token.IsCancellationRequested == true)
                return false;

            Process? process = null;
            try
            {
                AppendLog($"▶ {description}...");

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script)),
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

                await Task.Run(() =>
                {
                    while (!process.HasExited)
                    {
                        if (_cts?.Token.IsCancellationRequested == true)
                        {
                            try { process.Kill(entireProcessTree: true); } catch { }
                            break;
                        }
                        System.Threading.Thread.Sleep(200);
                    }
                });

                if (_cts?.Token.IsCancellationRequested == true)
                {
                    AppendLog("⏹ Operación cancelada por el usuario.");
                    return false;
                }

                int exitCode = process.ExitCode;
                if (exitCode == 0)
                {
                    AppendLog($"✅ {description} ejecutado correctamente.");
                    return true;
                }
                else
                {
                    AppendLog($"❌ {description} devolvió un error (código {exitCode}).");
                    if (!string.IsNullOrWhiteSpace(error))
                        AppendLog("Detalles: " + error.Trim());
                    return false;
                }
            }
            catch (Exception ex)
            {
                AppendLog($"❌ Error inesperado ejecutando PowerShell: {ex.Message}");
                return false;
            }
            finally
            {
                try { process?.Dispose(); } catch { }
            }
        }

        public void AppendLog(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            LogBox.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        }

        public void LogExternalAction(string message)
        {
            AppendLog("🌐 " + message);
        }

        private void AdvanceProgress(int step)
        {
            ProgressBar.Value += step;
            if (ProgressBar.Value > ProgressBar.Maximum)
                ProgressBar.Value = ProgressBar.Maximum;
        }

        private void UpdateProgressColor(bool success)
        {
            if (ProgressBar.Template.FindName("PART_Indicator", ProgressBar) is Rectangle indicator)
            {
                indicator.SetResourceReference(
                    Shape.FillProperty,
                    success ? "ThemeProgressFill" : "ThemeProgressFail");
            }
        }

        private void SetButtonsEnabled(bool enabled)
        {
            BtnQuickRepair.IsEnabled = enabled;
            BtnDeepScan.IsEnabled = enabled;
            BtnRestoreImage.IsEnabled = enabled;
            BtnResetNetwork.IsEnabled = enabled;
            BtnDiskCheck.IsEnabled = enabled;
            BtnDiskOptimization.IsEnabled = enabled;
            BtnTempCleanup.IsEnabled = enabled;
            BtnFullMaintenance.IsEnabled = enabled;
            BtnSystemInfo.IsEnabled = enabled;
            BtnAvanzado.IsEnabled = enabled;
            BtnDeepClean.IsEnabled = enabled;
            BtnUninstaller.IsEnabled = enabled;
            BtnFreeRam.IsEnabled = enabled;
            BtnCleanWindowsOld.IsEnabled = enabled;
            BtnCleanHistory.IsEnabled = enabled;
            BtnFixShortcuts.IsEnabled = enabled;
            BtnStartupScan.IsEnabled = enabled;
            BtnCheckDefender.IsEnabled = enabled;
            BtnBatteryReport.IsEnabled = enabled;
            BtnSpeedTest.IsEnabled = enabled;
        }

        private bool _closingMessageShown = false;

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_closingMessageShown) return;
            _closingMessageShown = true;

            AppendLog("Gracias por confiar en Mentum.");
            AppendLog("Este proyecto nació como un refugio y hoy es mi manera de dejar una huella.");
            AppendLog("Cada reparación, cada diagnóstico y cada pulso medido llevan un poco de esa calma que encontré en el código.");
            AppendLog("No puedo cambiar el mundo, pero puedo dejar esta chispa: el recordatorio de que incluso lo pequeño importa.");
            AppendLog("Hasta pronto… y que tu equipo siga latiendo con fuerza.");
            AppendLog("- MaRin Raizio");

            var ventana = new VentanaMensaje(
                titulo: "Mentum — Hasta pronto",
                mensaje: "Gracias por confiar en Mentum.\n" +
                                 "Este proyecto nació como un refugio y hoy es mi manera de dejar una huella.\n\n" +
                                 "Cada reparación, cada diagnóstico y cada pulso medido llevan un poco de esa calma que encontré en el código.\n" +
                                 "No puedo cambiar el mundo, pero puedo dejar esta chispa: el recordatorio de que incluso lo pequeño importa.\n\n" +
                                 "Hasta pronto… y que tu equipo siga latiendo con fuerza.\n" +
                                 "— MaRin Raizio",
                tipo: MensajeTipo.Despedida,
                mostrarCancelar: false
            );
            ventana.Owner = this;
            ventana.ShowDialog();
        }

        // ═══ HANDLERS DE BOTONES ═══

        private async void BtnQuickRepair_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                if (!await EnsureRestorePointAsync("Reparación rápida")) return;

                ProgressBar.Value = 0;
                int step = 100 / 2;
                bool allOk = true;

                allOk &= await RunCommand("sfc /scannow", "Verificación de archivos del sistema");
                AdvanceProgress(step);
                allOk &= await RunCommand("DISM /Online /Cleanup-Image /CheckHealth", "Chequeo rápido de imagen DISM");
                AdvanceProgress(step);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Reparación rápida completada." : "⚠️ Reparación rápida finalizada con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnRestoreImage_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                if (!await EnsureRestorePointAsync("Restauración de imagen DISM")) return;

                ProgressBar.Value = 0;
                bool allOk = await RunCommand("DISM /Online /Cleanup-Image /RestoreHealth", "Restauración de imagen DISM");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Restauración de imagen DISM completada." : "⚠️ Restauración finalizada con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnTempCleanup_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                bool allOk = await RunCommand("cleanmgr /sagerun:1", "Limpieza de archivos temporales");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Limpieza completada." : "⚠️ Limpieza finalizada con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnResetNetwork_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                int step = 100 / 5;
                var failed = new System.Collections.Generic.List<string>();

                async Task<bool> Paso(string cmd, string desc)
                {
                    bool ok = await RunCommand(cmd, desc);
                    if (!ok)
                        failed.Add(_lastExitCode >= 0 ? $"{desc} (código {_lastExitCode})" : desc);
                    AdvanceProgress(step);
                    return ok;
                }

                await Paso("ipconfig /release", "Liberación de IP");
                await Paso("ipconfig /renew", "Renovación de IP");
                await Paso("ipconfig /flushdns", "Flush DNS");
                bool winsockOk = await Paso("netsh winsock reset", "Reset Winsock");
                bool tcpipOk = await Paso("netsh int ip reset", "Reset TCP/IP");

                bool allOk = failed.Count == 0;
                UpdateProgressColor(allOk);
                AppendLog(allOk
                    ? "✅ Reinicio de red completado."
                    : $"⚠️ Reinicio de red finalizado con errores en: {string.Join(", ", failed)}.");

                if (winsockOk || tcpipOk)
                    AppendLog("🔄 Reinicia el equipo para que el restablecimiento de Winsock y TCP/IP se aplique por completo.");

                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnDeepScan_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                bool allOk = await RunCommand("DISM /Online /Cleanup-Image /ScanHealth", "Escaneo profundo DISM");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Escaneo profundo completado." : "⚠️ Escaneo finalizado con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnDiskCheck_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                var confirm = new VentanaMensaje("Confirmar CHKDSK", "CHKDSK puede tardar varios minutos y requerir un reinicio del sistema.\n\n¿Deseas continuar?", MensajeTipo.Advertencia, true);
                confirm.Owner = this;
                confirm.ShowDialog();
                if (!confirm.Confirmado) return;

                if (!await EnsureRestorePointAsync("Comprobación de disco CHKDSK")) return;

                ProgressBar.Value = 0;
                bool allOk = await RunCommand("chkdsk C: /F /R", "Comprobación de disco CHKDSK");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Comprobación de disco completada." : "⚠️ CHKDSK finalizado con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnDiskOptimization_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                bool allOk = await RunCommand("defrag C: /O", "Optimización de disco");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Optimización completada." : "⚠️ Optimización finalizada con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnDeepClean_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                var confirmClean = new VentanaMensaje("Confirmar limpieza profunda", "Esta operación eliminará cachés, temporales, Prefetch, la papelera de reciclaje y (si existe) la carpeta Windows.old de la actualización anterior.\n\nNo se puede deshacer. ¿Deseas continuar?", MensajeTipo.Advertencia, true);
                confirmClean.Owner = this;
                confirmClean.ShowDialog();
                if (!confirmClean.Confirmado) return;

                if (!await EnsureRestorePointAsync("Limpieza profunda del sistema")) return;

                ProgressBar.Value = 0;
                int step = 100 / 9;
                bool allOk = true;

                AppendLog("🧹 Iniciando limpieza profunda del sistema...");

                AppendLog("▶ Configurando cleanmgr para limpieza completa...");
                await Task.Run(() =>
                {
                    try
                    {
                        string[] categories = {
                            "Active Setup Temp Folders", "BranchCache", "Content Indexer Cleaner",
                            "D3D Shader Cache", "Delivery Optimization Files", "Device Driver Packages",
                            "Diagnostic Data Viewer database files", "Downloaded Program Files",
                            "Internet Cache Files", "Memory Dump Files", "Offline Pages Files",
                            "Old ChkDsk Files", "Previous Installations", "Recycle Bin",
                            "RetailDemo Offline Content", "Service Pack Cleanup",
                            "Setup Log Files", "System error memory dump files",
                            "System error minidump files", "Temporary Files",
                            "Temporary Setup Files", "Temporary Sync Files",
                            "Thumbnail Cache", "Update Cleanup", "Upgrade Discarded Files",
                            "User file versions", "Windows Defender", "Windows Error Reporting Files",
                            "Windows ESD installation files", "Windows Upgrade Log Files"
                        };
                        foreach (var cat in categories)
                        {
                            try
                            {
                                using var key = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(
                                    $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\{cat}");
                                key?.SetValue("StateFlags0064", 2, Microsoft.Win32.RegistryValueKind.DWord);
                            }
                            catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() => AppendLog($"⚠️ Error configurando registro: {ex.Message}"));
                    }
                });
                AppendLog("✅ Cleanmgr configurado.");
                AdvanceProgress(step);

                allOk &= await RunCommand("cleanmgr /sagerun:64", "Limpieza completa con cleanmgr");
                AdvanceProgress(step);

                allOk &= await RunCommand("net stop wuauserv", "Detener servicio Windows Update");
                AdvanceProgress(step);
                await Task.Run(() =>
                {
                    try
                    {
                        string wuPath = @"C:\Windows\SoftwareDistribution\Download";
                        if (System.IO.Directory.Exists(wuPath))
                        {
                            foreach (var f in System.IO.Directory.GetFiles(wuPath, "*", System.IO.SearchOption.AllDirectories))
                                try { System.IO.File.Delete(f); } catch { }
                            foreach (var d in System.IO.Directory.GetDirectories(wuPath))
                                try { System.IO.Directory.Delete(d, true); } catch { }
                        }
                        Dispatcher.Invoke(() => AppendLog("✅ Caché de Windows Update eliminada."));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() => AppendLog($"⚠️ Error limpiando Windows Update: {ex.Message}"));
                    }
                });
                await RunCommand("net start wuauserv", "Reiniciar servicio Windows Update");
                AdvanceProgress(step);

                await Task.Run(() =>
                {
                    string[] tempPaths = {
                        System.IO.Path.GetTempPath(),
                        @"C:\Windows\Temp"
                    };
                    int deleted = 0;
                    foreach (var path in tempPaths)
                    {
                        if (!System.IO.Directory.Exists(path)) continue;
                        foreach (var f in System.IO.Directory.GetFiles(path))
                            try { System.IO.File.Delete(f); deleted++; } catch { }
                        foreach (var d in System.IO.Directory.GetDirectories(path))
                            try { System.IO.Directory.Delete(d, true); deleted++; } catch { }
                    }
                    Dispatcher.Invoke(() => AppendLog($"✅ Carpetas Temp limpiadas ({deleted} elementos eliminados)."));
                });
                AdvanceProgress(step);

                await Task.Run(() =>
                {
                    string prefetch = @"C:\Windows\Prefetch";
                    int deleted = 0;
                    if (System.IO.Directory.Exists(prefetch))
                    {
                        foreach (var f in System.IO.Directory.GetFiles(prefetch, "*.pf"))
                            try { System.IO.File.Delete(f); deleted++; } catch { }
                    }
                    Dispatcher.Invoke(() => AppendLog($"✅ Prefetch limpiado ({deleted} archivos eliminados)."));
                });
                AdvanceProgress(step);

                allOk &= await RunPowerShell(
                    "Clear-RecycleBin -Force -ErrorAction SilentlyContinue",
                    "Vaciar papelera de reciclaje");
                AdvanceProgress(step);

                await Task.Run(() =>
                {
                    string thumbPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Microsoft\Windows\Explorer");
                    int deleted = 0;
                    if (System.IO.Directory.Exists(thumbPath))
                    {
                        foreach (var f in System.IO.Directory.GetFiles(thumbPath, "thumbcache_*.db"))
                            try { System.IO.File.Delete(f); deleted++; } catch { }
                    }
                    Dispatcher.Invoke(() => AppendLog($"✅ Caché de miniaturas limpiada ({deleted} archivos eliminados)."));
                });
                AdvanceProgress(step);

                if (System.IO.Directory.Exists(@"C:\Windows.old"))
                {
                    allOk &= await CleanWindowsOldInternal();
                }
                else
                {
                    AppendLog("ℹ️ No se encontró C:\\Windows.old. Omitiendo paso.");
                }
                AdvanceProgress(step);

                UpdateProgressColor(allOk);
                AppendLog(allOk
                    ? "✅ Limpieza profunda completada."
                    : "⚠️ Limpieza profunda finalizada con algunos errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnFreeRam_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                AppendLog("⚡ Iniciando liberación de memoria RAM...");
                AppendLog("ℹ️ Nota: Windows gestiona la RAM automáticamente, pero este proceso vaciará la memoria en espera para aliviar el sistema.");

                try
                {
                    var memBefore = new MEMORYSTATUSEX();
                    memBefore.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                    GlobalMemoryStatusEx(memBefore);
                    ulong freeRamBefore = memBefore.ullAvailPhys;

                    int procesosLimpiados = 0;

                    await Task.Run(() =>
                    {
                        foreach (var process in Process.GetProcesses())
                        {
                            try
                            {
                                IntPtr hProcess = OpenProcess(0x0100 | 0x0400, false, process.Id);
                                if (hProcess != IntPtr.Zero)
                                {
                                    if (EmptyWorkingSet(hProcess) != 0)
                                        procesosLimpiados++;

                                    CloseHandle(hProcess);
                                }
                            }
                            catch { }
                        }
                    });

                    await Task.Delay(1000);
                    var memAfter = new MEMORYSTATUSEX();
                    memAfter.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                    GlobalMemoryStatusEx(memAfter);
                    ulong freeRamAfter = memAfter.ullAvailPhys;

                    long diffBytes = (long)freeRamAfter - (long)freeRamBefore;
                    long diffMb = diffBytes / (1024 * 1024);

                    ProgressBar.Value = 100;
                    UpdateProgressColor(true);

                    if (diffMb > 0)
                    {
                        AppendLog($"✅ Memoria liberada. Se recuperaron {diffMb} MB de RAM ({procesosLimpiados} procesos optimizados).");
                        ToastNotifier.ShowAsync("Mentum", $"Se liberaron {diffMb} MB de RAM.");
                    }
                    else
                    {
                        AppendLog($"✅ Memoria optimizada. Tu sistema ya estaba eficiente ({procesosLimpiados} procesos ajustados).");
                        ToastNotifier.ShowAsync("Mentum", "La memoria ya estaba optimizada.");
                    }

                    NotifyCompletion(true);
                }
                catch (Exception ex)
                {
                    AppendLog($"❌ Error al liberar RAM: {ex.Message}");
                    UpdateProgressColor(false);
                    NotifyCompletion(false);
                }
            }
            finally { EndOperation(); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX() { this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        private async void BtnCleanWindowsOld_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                var confirm = new VentanaMensaje(
                    "Eliminar Windows.old",
                    "La carpeta 'Windows.old' contiene los archivos de tu sistema operativo anterior. " +
                    "Si todo funciona bien, es seguro eliminarla para recuperar decenas de GB.\n\n" +
                    "¿Deseas eliminarla permanentemente?",
                    MensajeTipo.Advertencia,
                    true);
                confirm.Owner = this;
                confirm.ShowDialog();
                if (!confirm.Confirmado) return;

                if (!await EnsureRestorePointAsync("Eliminar Windows.old")) return;

                ProgressBar.Value = 0;
                bool allOk = await CleanWindowsOldInternal();
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                if (allOk)
                {
                    ToastNotifier.ShowAsync("Mentum", "Windows.old eliminado correctamente.");
                }
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async Task<bool> CleanWindowsOldInternal()
        {
            string winOldPath = @"C:\Windows.old";

            if (!System.IO.Directory.Exists(@"\\?\C:\Windows.old") && !System.IO.Directory.Exists(winOldPath))
            {
                AppendLog("ℹ️ La carpeta C:\\Windows.old no existe o ya fue eliminada.");
                return true;
            }

            AppendLog("🧹 Preparando para eliminar C:\\Windows.old (puede tardar unos minutos)...");

            string extendedPath = @"\\?\C:\Windows.old";

            string cmd = $"takeown /f \"{extendedPath}\" /r /a /d y && " +
                         $"icacls \"{extendedPath}\" /grant *S-1-5-32-544:F /t /c && " +
                         $"rd /s /q \"{extendedPath}\"";

            bool ok = await RunCommand(cmd, "Eliminación de Windows.old");

            if (ok && !System.IO.Directory.Exists(winOldPath))
            {
                AppendLog("✅ Windows.old eliminado correctamente. Espacio recuperado.");
            }
            else if (!ok)
            {
                AppendLog("⚠️ El comando devolvió un error. Puede que algunos archivos estén en uso o protegidos por el sistema.");
                AppendLog("💡 Sugerencia: Si la carpeta persiste, intenta usar el Liberador de espacio en disco de Windows o reinicia el equipo.");
            }
            else
            {
                AppendLog("⚠️ El comando terminó, pero la carpeta C:\\Windows.old aún existe.");
                AppendLog("💡 Es posible que necesites reiniciar el equipo para que Windows libere los archivos bloqueados.");
            }

            return ok;
        }

        private async void BtnFullMaintenance_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                var confirmFull = new VentanaMensaje("Confirmar mantenimiento completo", "El mantenimiento completo ejecuta SFC, DISM, CHKDSK, desfragmentación, limpieza de historial, accesos directos y elimina Windows.old.\n\nPuede tardar más de 30 minutos. ¿Deseas continuar?", MensajeTipo.Advertencia, true);
                confirmFull.Owner = this;
                confirmFull.ShowDialog();
                if (!confirmFull.Confirmado) return;

                if (!await EnsureRestorePointAsync("Mantenimiento completo del sistema")) return;

                ProgressBar.Value = 0;
                int fullStep = 100 / 7;
                bool allOk = true;

                allOk &= await RunCommand("sfc /scannow", "Verificación de archivos del sistema"); AdvanceProgress(fullStep);
                allOk &= await RunCommand("DISM /Online /Cleanup-Image /RestoreHealth", "Restauración de imagen DISM"); AdvanceProgress(fullStep);
                allOk &= await RunCommand("chkdsk C: /F /R", "Comprobación de disco CHKDSK"); AdvanceProgress(fullStep);
                allOk &= await RunCommand("defrag C: /O", "Optimización de disco"); AdvanceProgress(fullStep);
                await CleanHistoryInternal(); AdvanceProgress(fullStep);
                await FixShortcutsInternal(); AdvanceProgress(fullStep);

                if (System.IO.Directory.Exists(@"C:\Windows.old"))
                {
                    allOk &= await CleanWindowsOldInternal();
                }
                else
                {
                    AppendLog("ℹ️ No se encontró C:\\Windows.old. Omitiendo paso.");
                }
                AdvanceProgress(fullStep);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Mantenimiento completo finalizado." : "⚠️ Mantenimiento completo finalizado con errores.");
                NotifyCompletion(allOk);
            }
            finally { EndOperation(); }
        }

        private async void BtnSystemInfo_Click(object sender, RoutedEventArgs e)
        {
            bool openWindow = false;
            if (!TryBeginOperation()) return;
            try
            {
                ProgressBar.Value = 0;
                bool allOk = await RunCommand("systeminfo", "Información del sistema");
                AdvanceProgress(100);

                UpdateProgressColor(allOk);
                AppendLog(allOk ? "✅ Información del sistema mostrada." : "⚠️ Información del sistema finalizada con errores.");
                openWindow = true;
            }
            finally { EndOperation(); }

            if (openWindow)
            {
                VentanaInfoSistema ventana = new VentanaInfoSistema();
                ventana.Owner = this;
                ventana.ShowDialog();
            }
        }

        private void BtnAvanzado_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("▶ Opciones avanzadas abiertas.");
            VentanaAvanzada ventana = new VentanaAvanzada(this);
            ventana.Owner = this;
            ventana.ShowDialog();
        }

        private void BtnUninstaller_Click(object sender, RoutedEventArgs e)
        {
            var advertencia = new VentanaMensaje(
                titulo: "⚠️ ADVERTENCIA DE RIESGO",
                mensaje: "Estás a punto de entrar al gestor de apps de Mentum.\n\n" +
                         "Aunque Mentum tiene protecciones (como la lista blanca), eliminar software siempre conlleva riesgos. " +
                         "Revisa cuidadosamente lo que vas a quitar.\n\n" +
                         "No nos hacemos responsables de daños al sistema o pérdida de datos. ¿Entiendes los riesgos?",
                tipo: MensajeTipo.Peligro,
                mostrarCancelar: true,
                textoAceptar: "Acepto el riesgo",
                textoCancelar: "Cancelar");
            advertencia.Owner = this;
            advertencia.ShowDialog();

            if (advertencia.Confirmado)
            {
                AppendLog("▶ Abriendo gestor de apps preinstaladas...");
                var ventana = new VentanaDesinstalador(this);
                ventana.Owner = this;
                ventana.ShowDialog();
            }
            else
            {
                AppendLog("⏹ El usuario canceló la apertura del desinstalador.");
            }
        }

        private void BtnSpeedTest_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("🏎 Abriendo test de velocidad de red...");
            var ventana = new VentanaVelocimetro(this);
            ventana.Owner = this;
            ventana.ShowDialog();
        }

        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Toggle();
            UpdateThemeToggleUI();

            if (ThemeManager.Current == ThemeKind.Christmas)
            {
                try { ChristmasChime.Play(); } catch { }

                if (this.FindName("TxtVersionLine") is TextBlock versionLine)
                {
                    var pulse = new DoubleAnimation(1.0, 0.3, TimeSpan.FromMilliseconds(180))
                    {
                        AutoReverse = true,
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                    };
                    versionLine.BeginAnimation(TextBlock.OpacityProperty, pulse);
                }
            }

            AppendLog(ThemeManager.Current switch
            {
                ThemeKind.Dark => "🌙 Tema oscuro activado.",
                ThemeKind.Light => "☀️ Tema claro activado.",
                ThemeKind.Christmas => "🎄 Tema navideño activado.",
                _ => ""
            });
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            AppendLog("⏹ Solicitud de cancelación enviada...");
        }

        private void BtnExportLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string filename = $"mentum_log_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                string path = System.IO.Path.Combine(desktop, filename);

                var range = new System.Windows.Documents.TextRange(
                    LogBox.Document.ContentStart,
                    LogBox.Document.ContentEnd);
                string logText = range.Text;

                System.IO.File.WriteAllText(path, logText, Encoding.UTF8);
                AppendLog($"💾 Log exportado a: {filename}");
            }
            catch (Exception ex)
            {
                AppendLog($"❌ No se pudo exportar el log: {ex.Message}");
            }
        }

        private async void BtnCleanHistory_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation(allowCancel: false)) return;
            try
            {
                ProgressBar.Value = 0;
                AppendLog("🕵 Iniciando limpieza de historial...");
                await CleanHistoryInternal();
                ProgressBar.Value = 100;
                UpdateProgressColor(true);
                AppendLog("✅ Limpieza de historial completada.");
                NotifyCompletion(true);
            }
            finally { EndOperation(); }
        }

        private async Task CleanHistoryInternal()
        {
            await Task.Run(() =>
            {
                int cleaned = 0;
                string recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                foreach (var f in System.IO.Directory.GetFiles(recent))
                    try { System.IO.File.Delete(f); cleaned++; } catch { }
                try
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths", true);
                    if (key != null)
                        foreach (var v in key.GetValueNames())
                            try { key.DeleteValue(v); cleaned++; } catch { }
                }
                catch { }
                try
                {
                    using var key2 = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\WordWheelQuery", true);
                    if (key2 != null)
                        foreach (var v in key2.GetValueNames())
                            try { key2.DeleteValue(v); cleaned++; } catch { }
                }
                catch { }
                try { Dispatcher.Invoke(() => System.Windows.Clipboard.Clear()); } catch { }
                string jumpLists = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Recent\AutomaticDestinations");
                if (System.IO.Directory.Exists(jumpLists))
                    foreach (var f in System.IO.Directory.GetFiles(jumpLists))
                        try { System.IO.File.Delete(f); cleaned++; } catch { }
                Dispatcher.Invoke(() => AppendLog(
                    $"✅ Historial limpiado ({cleaned} elementos eliminados)."));
            });
        }

        private async void BtnFixShortcuts_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation(allowCancel: false)) return;
            try
            {
                ProgressBar.Value = 0;
                AppendLog("🔗 Buscando accesos directos rotos...");
                try
                {
                    int removed = await FixShortcutsInternal();
                    ProgressBar.Value = 100;
                    UpdateProgressColor(true);
                    AppendLog(removed > 0
                        ? $"✅ Se eliminaron {removed} accesos directos rotos."
                        : "✅ No se encontraron accesos directos rotos.");
                    NotifyCompletion(true);
                }
                catch (Exception ex)
                {
                    AppendLog($"❌ Error al reparar accesos directos: {ex.Message}");
                    UpdateProgressColor(false);
                    NotifyCompletion(false);
                }
            }
            finally { EndOperation(); }
        }

        private async Task<int> FixShortcutsInternal()
        {
            return await Task.Run(() =>
            {
                int removed = 0;
                string[] searchPaths = {
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                };

                foreach (var folder in searchPaths)
                {
                    try
                    {
                        if (!System.IO.Directory.Exists(folder)) continue;

                        string[] lnkFiles;
                        try
                        {
                            lnkFiles = System.IO.Directory.GetFiles(
                                folder, "*.lnk", System.IO.SearchOption.AllDirectories);
                        }
                        catch (Exception exScan)
                        {
                            Dispatcher.Invoke(() => AppendLog(
                                $"  ⚠️ No se pudo escanear '{folder}': {exScan.Message}"));
                            continue;
                        }

                        foreach (var lnk in lnkFiles)
                        {
                            try
                            {
                                var shell = new IWshRuntimeLibrary.WshShell();
                                var shortcut = (IWshRuntimeLibrary.IWshShortcut)shell.CreateShortcut(lnk);
                                string target = shortcut.TargetPath;
                                if (!string.IsNullOrEmpty(target) &&
                                    !System.IO.File.Exists(target) &&
                                    !System.IO.Directory.Exists(target))
                                {
                                    System.IO.File.Delete(lnk);
                                    removed++;
                                    Dispatcher.Invoke(() => AppendLog(
                                        $"  🗑 Eliminado: {System.IO.Path.GetFileName(lnk)}"));
                                }
                            }
                            catch { }
                        }
                    }
                    catch (Exception exFolder)
                    {
                        Dispatcher.Invoke(() => AppendLog(
                            $"  ⚠️ Error procesando '{folder}': {exFolder.Message}"));
                    }
                }
                return removed;
            });
        }

        private void BtnStartupScan_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("🚀 Abriendo administrador de programas de inicio...");
            var ventana = new VentanaStartup(this);
            ventana.Owner = this;
            ventana.ShowDialog();
        }

        private async void BtnCheckDefender_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation(allowCancel: false)) return;
            try
            {
                AppendLog("🛡 Verificando Windows Defender y Firewall...");

                string script =
                    "try { " +
                    "  $mp = Get-MpComputerStatus; " +
                    "  Write-Output ('AV_REALTIME=' + $mp.RealTimeProtectionEnabled); " +
                    "  Write-Output ('AV_ENABLED=' + $mp.AntivirusEnabled); " +
                    "} catch { " +
                    "  Write-Output 'AV_REALTIME=DESCONOCIDO'; " +
                    "  Write-Output 'AV_ENABLED=DESCONOCIDO'; " +
                    "} " +
                    "try { " +
                    "  Get-CimInstance -Namespace 'root/SecurityCenter2' -ClassName AntiVirusProduct -ErrorAction Stop | " +
                    "  ForEach-Object { Write-Output ('AV_PRODUCT=' + $_.displayName + '|' + $_.productState) } " +
                    "} catch { } " +
                    "Get-NetFirewallProfile | ForEach-Object { Write-Output ('FW_' + $_.Name.ToUpper() + '=' + $_.Enabled) }";

                (bool ok, string output, string error) = await RunPowerShellCaptured(script);

                if (!ok)
                {
                    AppendLog("❌ No se pudo completar la verificación.");
                    if (!string.IsNullOrWhiteSpace(error))
                        AppendLog("Detalles: " + error.Trim());
                    return;
                }

                var values = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var avProducts = new System.Collections.Generic.List<(string name, bool active)>();
                foreach (var line in output.Split('\n'))
                {
                    var parts = line.Trim().Split('=', 2);
                    if (parts.Length != 2) continue;

                    string key = parts[0].Trim();
                    string val = parts[1].Trim();

                    if (key.Equals("AV_PRODUCT", StringComparison.OrdinalIgnoreCase))
                    {
                        int sep = val.LastIndexOf('|');
                        string name = sep >= 0 ? val.Substring(0, sep).Trim() : val;
                        bool active = true;
                        if (sep >= 0 && int.TryParse(val.Substring(sep + 1).Trim(), out int state))
                            active = (state & 0x1000) != 0;
                        if (!string.IsNullOrWhiteSpace(name)) avProducts.Add((name, active));
                    }
                    else
                    {
                        values[key] = val;
                    }
                }

                var nonDefender = avProducts
                    .Where(p => p.name.IndexOf("Windows Defender", StringComparison.OrdinalIgnoreCase) < 0
                             && p.name.IndexOf("Microsoft Defender", StringComparison.OrdinalIgnoreCase) < 0)
                    .ToList();

                var thirdParty = nonDefender
                    .Where(p => p.active)
                    .Select(p => p.name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var thirdPartyStale = nonDefender
                    .Where(p => !p.active)
                    .Select(p => p.name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(n => !thirdParty.Contains(n, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                bool defenderOff =
                    values.TryGetValue("AV_ENABLED", out var avEn) &&
                    avEn.Equals("False", StringComparison.OrdinalIgnoreCase);

                string Icon(string key) =>
                    values.TryGetValue(key, out var v) && v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "✅" :
                    values.TryGetValue(key, out var v2) && v2.Equals("False", StringComparison.OrdinalIgnoreCase) ? "⚠️" : "❔";

                string Estado(string key) =>
                    values.TryGetValue(key, out var v)
                        ? (v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "activado"
                           : v.Equals("False", StringComparison.OrdinalIgnoreCase) ? "desactivado"
                           : "no disponible")
                        : "no disponible";

                AppendLog("🛡 Windows Defender");
                if (defenderOff && thirdParty.Count > 0)
                {
                    AppendLog($"   ℹ️ Defender está en pausa porque tienes otro antivirus activo: {string.Join(", ", thirdParty)}");
                    AppendLog("   (esto es normal: Windows lo desactiva para evitar conflictos)");
                }
                else
                {
                    AppendLog($"   {Icon("AV_ENABLED")} Antivirus: {Estado("AV_ENABLED")}");
                    AppendLog($"   {Icon("AV_REALTIME")} Protección en tiempo real: {Estado("AV_REALTIME")}");
                    if (thirdParty.Count > 0)
                        AppendLog($"   ℹ️ Antivirus adicional detectado: {string.Join(", ", thirdParty)}");
                }

                if (thirdPartyStale.Count > 0)
                    AppendLog($"   ℹ️ Registrado pero inactivo: {string.Join(", ", thirdPartyStale)} (posible resto de un antivirus ya desinstalado)");

                AppendLog("🔥 Firewall de Windows");
                AppendLog($"   {Icon("FW_DOMAIN")} Perfil de dominio: {Estado("FW_DOMAIN")}");
                AppendLog($"   {Icon("FW_PRIVATE")} Perfil privado: {Estado("FW_PRIVATE")}");
                AppendLog($"   {Icon("FW_PUBLIC")} Perfil público: {Estado("FW_PUBLIC")}");

                bool firewallOff = new[] { "FW_DOMAIN", "FW_PRIVATE", "FW_PUBLIC" }
                    .Any(k => values.TryGetValue(k, out var fv) &&
                              fv.Equals("False", StringComparison.OrdinalIgnoreCase));
                bool avUncovered = defenderOff && thirdParty.Count == 0;

                if (firewallOff || avUncovered)
                    AppendLog("⚠️ Hay al menos una protección desactivada. Revisa Configuración de Windows > Privacidad y seguridad.");
                else
                    AppendLog("✅ Todo en orden: tu equipo tiene protección antivirus y firewall activos.");
            }
            finally { EndOperation(); }
        }

        private async Task<(bool success, string output, string error)> RunPowerShellCaptured(string script)
        {
            Process? process = null;
            string tempScript = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mentum_ps_check.ps1");
            try
            {
                System.IO.File.WriteAllText(tempScript, script, System.Text.Encoding.UTF8);

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + tempScript + "\"",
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
            finally
            {
                try { System.IO.File.Delete(tempScript); } catch { }
                try { process?.Dispose(); } catch { }
            }
        }

        private async void BtnBatteryReport_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBeginOperation()) return;
            try
            {
                AppendLog("🔋 Generando reporte de batería...");

                try
                {
                    string reportPath = System.IO.Path.Combine(
                        System.IO.Path.GetTempPath(), "mentum_battery_report.html");

                    bool ok = await RunCommand(
                        $"powercfg /batteryreport /output \"{reportPath}\"",
                        "Generación del reporte de batería");

                    if (ok && System.IO.File.Exists(reportPath))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = reportPath,
                            UseShellExecute = true
                        });
                        AppendLog("✅ Reporte de batería abierto en tu navegador.");
                    }
                    else
                    {
                        AppendLog("⚠️ No se pudo generar el reporte. Es posible que este equipo no tenga batería (equipos de escritorio).");
                    }
                }
                catch (Exception ex)
                {
                    AppendLog($"❌ Error al generar el reporte de batería: {ex.Message}");
                }
            }
            finally { EndOperation(); }
        }

        private void BtnChangelog_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new VentanaChangelog();
            ventana.Owner = this;
            ventana.ShowDialog();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("▶ Cerrando Mentum... Gracias por confiar :)");
            this.Close();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }
    }
}