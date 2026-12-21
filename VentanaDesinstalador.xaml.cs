using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace MentumLauncher
{
    public partial class VentanaDesinstalador : Window
    {
        private MainWindow _mainWindow;

        public ObservableCollection<AppViewModel> Apps { get; } = new ObservableCollection<AppViewModel>();

        private bool _isScanning = false;

        // ═══ Reloj de operación ═══
        private readonly System.Diagnostics.Stopwatch _opStopwatch = new();
        private readonly System.Windows.Threading.DispatcherTimer _opTimer = new();

        public VentanaDesinstalador(MainWindow mainWindow)
        {
            InitializeComponent();
            WindowAnimations.EnableFadeIn(this);

            _mainWindow = mainWindow;

            this.DataContext = this;

            var view = (CollectionViewSource)this.Resources["GroupedApps"];
            view.Source = Apps;

            Apps.CollectionChanged += (s, e) => UpdateSelectedCount();

            // Timer para actualizar el cronómetro cada segundo
            _opTimer.Interval = TimeSpan.FromSeconds(1);
            _opTimer.Tick += (s, e) =>
            {
                if (_opStopwatch.IsRunning && TxtTiempo != null)
                    TxtTiempo.Text = $"  {_opStopwatch.Elapsed:mm\\:ss}";
            };

            this.Loaded += async (s, e) => await ScanAppsAsync();
        }

        private async Task ScanAppsAsync()
        {
            if (_isScanning) return;
            _isScanning = true;
            BtnUninstall.IsEnabled = false;
            BtnUninstall.Content = "Escaneando...";

            _mainWindow.AppendLog("🔍 Iniciando escaneo de apps de la Microsoft Store...");

            try
            {
                var uwpApps = await UninstallerManager.GetUwpAppsAsync();
                _mainWindow.AppendLog($"ℹ️ El escáner encontró {uwpApps.Count} apps en el sistema.");

                Apps.Clear();

                bool showAll = ChkAdvanced.IsChecked == true;
                int visibleCount = 0;

                var sortedApps = uwpApps.OrderBy(a =>
                    a.IsProtected ? 1 :
                    a.IsCaution ? 2 :
                    a.IsBloatware ? 3 : 4
                ).ThenBy(a => a.DisplayName).ToList();

                foreach (var app in sortedApps)
                {
                    if (app.IsProtected && !showAll) continue;

                    var vm = new AppViewModel
                    {
                        App = app,
                        CanBeUninstalled = !app.IsProtected
                    };

                    if (app.IsProtected)
                    {
                        vm.Category = "PROTEGIDAS POR EL SISTEMA";
                        vm.Description = "Componente esencial de Windows. No se puede desinstalar.";
                    }
                    else if (app.IsCaution)
                    {
                        vm.Category = "REVISAR ANTES ⚠️";
                        vm.Description = "App útil de Windows. Quitarla puede afectar algunas funciones.";
                    }
                    else if (app.IsBloatware)
                    {
                        vm.Category = "RELLENO DE WINDOWS";
                        vm.Description = "Aplicación preinstalada por Microsoft. Segura de quitar.";
                    }
                    else
                    {
                        vm.Category = "OTRAS APLICACIONES INSTALADAS 📦";
                        vm.Description = "Instalada por el usuario o el fabricante del equipo. Revisa si la necesitas.";
                    }

                    vm.PropertyChanged += (s, e) =>
                    {
                        if (e.PropertyName == nameof(AppViewModel.IsSelected))
                            UpdateSelectedCount();
                    };

                    Apps.Add(vm);
                    visibleCount++;
                }

                _mainWindow.AppendLog($"✅ Mostrando {visibleCount} apps en la lista (Modo avanzado: {showAll}).");
            }
            catch (Exception ex)
            {
                _mainWindow.AppendLog("❌ Error escaneando apps UWP: " + ex.Message);
                VentanaMensaje.Mostrar("Error de escaneo", "No se pudieron escanear las apps:\n" + ex.Message, MensajeTipo.Error);
            }
            finally
            {
                _isScanning = false;
                UpdateSelectedCount();
            }
        }

        private void UpdateSelectedCount()
        {
            int count = Apps.Count(a => a.IsSelected && a.CanBeUninstalled);
            BtnUninstall.Content = $"▶ Quitar seleccionadas ( {count} )";
            BtnUninstall.IsEnabled = count > 0 && !_isScanning;
        }

        private async void ChkAdvanced_Changed(object sender, RoutedEventArgs e)
        {
            if (this.IsLoaded)
            {
                await ScanAppsAsync();
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await ScanAppsAsync();
        }

        private async void BtnUninstall_Click(object sender, RoutedEventArgs e)
        {
            var toRemove = Apps.Where(a => a.IsSelected && a.CanBeUninstalled).Select(a => a.App).ToList();
            if (toRemove.Count == 0) return;

            string nombres = string.Join(", ", toRemove.Take(3).Select(a => a.DisplayName));
            if (toRemove.Count > 3) nombres += $" y {toRemove.Count - 3} más";

            var confirm = new VentanaMensaje(
                titulo: "Confirmar: quitar apps",
                mensaje: $"Vas a quitar {toRemove.Count} app(s): {nombres}.\n\n" +
                         (ChkRestorePoint.IsChecked == true ? "Antes se creará un punto de restauración.\n\n" : "") +
                         "Podrás reinstalarlas desde Microsoft Store, pero sus datos se perderán. ¿Continuar?",
                tipo: MensajeTipo.Advertencia,
                mostrarCancelar: true,
                textoAceptar: "Sí, quitar",
                textoCancelar: "No, regresar");

            confirm.Owner = this;
            confirm.ShowDialog();

            if (!confirm.Confirmado) return;

            // ═══ PREPARAR UI PARA EL PROGRESO ═══
            BotonesPanel.Visibility = Visibility.Collapsed;
            OpcionesPanel.IsEnabled = false;
            AppsList.IsEnabled = false;
            BtnClose.IsEnabled = false;
            ProgresoPanel.Visibility = Visibility.Visible;
            BarraProgreso.Value = 0;

            // ═══ Arrancar cronómetro ═══
            _opStopwatch.Restart();
            _opTimer.Start();

            if (ChkRestorePoint.IsChecked == true)
            {
                TxtProgreso.Text = "Creando punto de restauración...";
                _mainWindow.AppendLog("💾 Creando punto de restauración antes de quitar apps...");
                bool ok = await RestorePointManager.CreateAsync("Mentum — Quitar Apps Preinstaladas");
                if (ok) _mainWindow.AppendLog("✅ Punto de restauración creado.");
                else _mainWindow.AppendLog("⚠️ No se pudo crear el punto de restauración.");
            }

            _mainWindow.AppendLog($"🧹 Iniciando desinstalación de {toRemove.Count} apps...");

            int successCount = 0;
            int current = 0;

            foreach (var app in toRemove)
            {
                current++;
                // Actualizar la barra y el texto
                TxtProgreso.Text = $"Quitando ({current}/{toRemove.Count}): {app.DisplayName}...";
                BarraProgreso.Value = ((double)current / toRemove.Count) * 100;

                _mainWindow.AppendLog($"⏳ Quitando {app.DisplayName}...");
                bool result = await UninstallerManager.UninstallAsync(app);

                if (result)
                {
                    _mainWindow.AppendLog($"✅ {app.DisplayName} eliminada correctamente.");
                    successCount++;
                }
                else
                {
                    _mainWindow.AppendLog($"❌ Error al quitar {app.DisplayName}.");
                }
            }

            _mainWindow.AppendLog($"🏁 Proceso finalizado. {successCount} de {toRemove.Count} apps eliminadas.");
            ToastNotifier.ShowAsync("Mentum", $"Se quitaron {successCount} apps correctamente.");

            // ═══ RESTAURAR UI ═══
            _opStopwatch.Stop();
            _opTimer.Stop();
            TxtTiempo.Text = "";
            ProgresoPanel.Visibility = Visibility.Collapsed;
            BotonesPanel.Visibility = Visibility.Visible;
            OpcionesPanel.IsEnabled = true;
            AppsList.IsEnabled = true;
            BtnClose.IsEnabled = true;

            await ScanAppsAsync();
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) this.DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            // Evitar que se cierre si está en proceso de desinstalación
            if (BotonesPanel.Visibility == Visibility.Collapsed) return;

            _mainWindow.AppendLog("▶ Cerrando gestor de apps preinstaladas...");
            this.Close();
        }
    }

    public class CategoryColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string category = value as string ?? "";

            if (category.Contains("PROTEGIDAS"))
                return Application.Current.TryFindResource("ThemeBtnFeaturedFg") ?? new SolidColorBrush(Color.FromRgb(0xC4, 0xB5, 0xFD));

            if (category.Contains("REVISAR"))
                return Application.Current.TryFindResource("ThemeBtnRedFg") ?? new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));

            if (category.Contains("RELLENO"))
                return Application.Current.TryFindResource("ThemeBtnAmberFg") ?? new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D));

            return Application.Current.TryFindResource("ThemeBtnGreenFg") ?? new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}