using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace MentumLauncher
{
    public partial class VentanaInfoSistema : Window
    {
        private DispatcherTimer updateTimer;
        private PerformanceCounter cpuCounter;
        private PerformanceCounter ramCounter;
        private float ramTotal;
        private float netMaxMbps = 100f; // cap for progress bar

        private long _netPrevReceived;
        private long _netPrevSent;
        private DateTime _netPrevSampleTime;
        private bool _netAvailable;

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        public VentanaInfoSistema()
        {
            InitializeComponent();
            WindowAnimations.EnableFadeIn(this);

            // Inicializar contadores
            cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            ramCounter = new PerformanceCounter("Memory", "Available MBytes");
            ramTotal = GetTotalMemoryInMBytes();

            try
            {
                (long recv, long sent) = GetNetworkTotals();
                _netPrevReceived = recv;
                _netPrevSent = sent;
                _netPrevSampleTime = DateTime.Now;
                _netAvailable = true;
            }
            catch
            {
                _netAvailable = false;
            }

            updateTimer = new DispatcherTimer();
            updateTimer.Interval = TimeSpan.FromSeconds(1);
            updateTimer.Tick += UpdateTimer_Tick;
            updateTimer.Start();

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady)
                {
                    DiskList.Items.Add(
                        $"Disco {drive.Name} - Total: {drive.TotalSize / (1024 * 1024 * 1024)} GB, Libre: {drive.AvailableFreeSpace / (1024 * 1024 * 1024)} GB"
                    );
                }
            }

            ShowSystemDetails();

            // Mostrar el último resultado de velocidad si lo hay
            RefreshLastResult();

            // Cargar salud SMART en segundo plano
            _ = LoadDiskHealthAsync();

            this.Closing += VentanaInfoSistema_Closing;
        }

        private void RefreshLastResult()
        {
            try
            {
                var history = SpeedTestHistory.Load();
                if (history.Count == 0)
                {
                    SpeedTestResult.Text = "Sin probar aún";
                }
                else
                {
                    var last = history[history.Count - 1];
                    SpeedTestResult.Text = $"Último: ↓ {last.DownloadMbps:F1} · ↑ {last.UploadMbps:F1} · {last.PingMs} ms";
                }
            }
            catch
            {
                SpeedTestResult.Text = "Sin probar aún";
            }
        }

        private async Task LoadDiskHealthAsync()
        {
            SmartList.Items.Clear();
            SmartList.Items.Add("Consultando estado SMART de los discos...");

            try
            {
                string script = @"
$ErrorActionPreference = 'SilentlyContinue'
Get-PhysicalDisk | ForEach-Object {
    $d = $_
    $c = $null
    try { $c = $d | Get-StorageReliabilityCounter -ErrorAction Stop } catch {}
    $temp = 'N/A'
    if ($c -ne $null -and $c.Temperature -ne $null -and $c.Temperature -gt 0) { $temp = $c.Temperature }
    $wear = 'N/A'
    if ($c -ne $null -and $c.Wear -ne $null) { $wear = $c.Wear }
    $hours = 'N/A'
    if ($c -ne $null -and $c.PowerOnHours -ne $null) { $hours = $c.PowerOnHours }
    Write-Output ('SMART|' + $d.FriendlyName + '|' + $d.MediaType + '|' + $d.HealthStatus + '|' + $d.Size + '|' + $temp + '|' + $wear + '|' + $hours)
}
";
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));

                string output = await Task.Run(() =>
                {
                    using var p = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "powershell.exe",
                            Arguments = "-NoProfile -NonInteractive -EncodedCommand " + encoded,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            StandardOutputEncoding = System.Text.Encoding.UTF8,
                            StandardErrorEncoding = System.Text.Encoding.UTF8
                        }
                    };
                    p.Start();
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    return o;
                });

                SmartList.Items.Clear();
                var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int count = 0;

                foreach (var line in lines)
                {
                    var trimmed = line.Trim();
                    if (!trimmed.StartsWith("SMART|")) continue;
                    var parts = trimmed.Split('|');
                    if (parts.Length < 8) continue;

                    string name = parts[1].Trim();
                    string media = parts[2].Trim();
                    string health = parts[3].Trim();
                    string sizeStr = parts[4].Trim();
                    string temp = parts[5].Trim();
                    string wear = parts[6].Trim();
                    string hours = parts[7].Trim();

                    string mediaLabel = media switch
                    {
                        "3" => "HDD",
                        "4" => "SSD",
                        "HDD" => "HDD",
                        "SSD" => "SSD",
                        "Unspecified" => "Disco",
                        "" => "Disco",
                        _ => media
                    };

                    string healthLabel = health switch
                    {
                        "0" => "✅ Saludable",
                        "1" => "⚠️ Precaución",
                        "2" => "❌ Crítico",
                        "Healthy" => "✅ Saludable",
                        "Warning" => "⚠️ Precaución",
                        "Unhealthy" => "❌ Crítico",
                        _ => "❔ " + health
                    };

                    string sizeLabel = "";
                    if (long.TryParse(sizeStr, out long bytes) && bytes > 0)
                    {
                        double gb = bytes / (1024.0 * 1024.0 * 1024.0);
                        sizeLabel = gb >= 1000 ? $"{gb / 1024.0:F1} TB" : $"{gb:F0} GB";
                    }

                    var extras = new List<string>();
                    if (sizeLabel != "") extras.Add(sizeLabel);
                    if (temp != "N/A" && int.TryParse(temp, out int t)) extras.Add($"{t}°C");
                    if (wear != "N/A" && int.TryParse(wear, out int w)) extras.Add($"desgaste {w}%");
                    if (hours != "N/A" && long.TryParse(hours, out long h)) extras.Add($"{h} h");

                    string extraText = extras.Count > 0 ? " · " + string.Join(" · ", extras) : "";
                    SmartList.Items.Add($"{mediaLabel}: {name} — {healthLabel}{extraText}");
                    count++;
                }

                if (count == 0)
                {
                    SmartList.Items.Add("No se encontró información SMART disponible en este equipo.");
                }
            }
            catch (Exception ex)
            {
                SmartList.Items.Clear();
                SmartList.Items.Add("No se pudo consultar el estado SMART: " + ex.Message);
            }
        }

        private void UpdateTimer_Tick(object? sender, EventArgs e)
        {
            float cpuUsage = cpuCounter.NextValue();
            CpuBar.Value = cpuUsage;
            CpuLabel.Text = $"{cpuUsage:F1}%";

            float ramAvailable = ramCounter.NextValue();
            float ramUsed = ramTotal - ramAvailable;
            float ramUsagePercent = (ramUsed / ramTotal) * 100;

            RamBar.Value = ramUsagePercent;
            RamLabel.Text = $"{ramUsed:F0} MB usados / {ramTotal:F0} MB totales";

            if (_netAvailable)
            {
                try
                {
                    (long recvNow, long sentNow) = GetNetworkTotals();
                    double elapsed = (DateTime.Now - _netPrevSampleTime).TotalSeconds;
                    if (elapsed <= 0) elapsed = 1;

                    float recvBytes = (float)Math.Max(0, (recvNow - _netPrevReceived) / elapsed);
                    float sentBytes = (float)Math.Max(0, (sentNow - _netPrevSent) / elapsed);

                    string recvStr = recvBytes >= 1024 * 1024
                        ? $"{recvBytes / (1024f * 1024f):F1} MB/s"
                        : $"{recvBytes / 1024f:F0} KB/s";
                    string sentStr = sentBytes >= 1024 * 1024
                        ? $"{sentBytes / (1024f * 1024f):F1} MB/s"
                        : $"{sentBytes / 1024f:F0} KB/s";
                    NetLabel.Text = $"↓ {recvStr}  ↑ {sentStr}";

                    float totalMb = (recvBytes + sentBytes) / (1024f * 1024f);
                    NetBar.Value = Math.Min((totalMb / netMaxMbps) * 100f, 100f);

                    _netPrevReceived = recvNow;
                    _netPrevSent = sentNow;
                    _netPrevSampleTime = DateTime.Now;
                }
                catch
                {
                    NetLabel.Text = "↓ -- KB/s  ↑ -- KB/s";
                }
            }
            else
            {
                NetLabel.Text = "Sin datos de red disponibles";
            }
        }

        private static (long received, long sent) GetNetworkTotals()
        {
            long totalReceived = 0;
            long totalSent = 0;

            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up
                          && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback);

            foreach (var ni in interfaces)
            {
                try
                {
                    var stats = ni.GetIPv4Statistics();
                    totalReceived += stats.BytesReceived;
                    totalSent += stats.BytesSent;
                }
                catch { }
            }

            return (totalReceived, totalSent);
        }

        private float GetTotalMemoryInMBytes()
        {
            float totalMemory = 0;
            var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                totalMemory = Convert.ToSingle(obj["TotalPhysicalMemory"]) / (1024 * 1024);
            }
            return totalMemory;
        }

        private void ShowSystemDetails()
        {
            try
            {
                var cpuSearcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
                foreach (ManagementObject obj in cpuSearcher.Get())
                {
                    SystemDetailsList.Items.Add($"Procesador: {obj["Name"]}");
                }

                var archSearcher = new ManagementObjectSearcher("SELECT SystemType FROM Win32_ComputerSystem");
                foreach (ManagementObject obj in archSearcher.Get())
                {
                    SystemDetailsList.Items.Add($"Arquitectura: {obj["SystemType"]}");
                }

                var osSearcher = new ManagementObjectSearcher("SELECT Caption, Version FROM Win32_OperatingSystem");
                foreach (ManagementObject obj in osSearcher.Get())
                {
                    SystemDetailsList.Items.Add($"Sistema operativo: {obj["Caption"]} (Versión {obj["Version"]})");
                }

                var gpuSearcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
                foreach (ManagementObject obj in gpuSearcher.Get())
                {
                    SystemDetailsList.Items.Add($"Tarjeta gráfica: {obj["Name"]}");
                }
            }
            catch (Exception ex)
            {
                SystemDetailsList.Items.Add($"Error al obtener detalles del sistema: {ex.Message}");
            }
        }

        private void BtnSpeedTest_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new VentanaVelocimetro(this.Owner as MainWindow);
            ventana.Owner = this;
            ventana.ShowDialog();
            RefreshLastResult();
        }

        private void BtnRefrescar_Click(object sender, RoutedEventArgs e)
        {
            DiskList.Items.Clear();
            SystemDetailsList.Items.Clear();

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady)
                {
                    DiskList.Items.Add(
                        $"Disco {drive.Name} - Total: {drive.TotalSize / (1024 * 1024 * 1024)} GB, Libre: {drive.AvailableFreeSpace / (1024 * 1024 * 1024)} GB"
                    );
                }
            }

            ShowSystemDetails();
            _ = LoadDiskHealthAsync();
        }

        private void BtnCopiar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var lines = new List<string>();

                lines.Add("=== DETALLES DEL SISTEMA ===");
                foreach (var item in SystemDetailsList.Items)
                    lines.Add(item?.ToString() ?? "");

                lines.Add("");
                lines.Add("=== DISCOS ===");
                foreach (var item in DiskList.Items)
                    lines.Add(item?.ToString() ?? "");

                lines.Add("");
                lines.Add("=== SALUD DE DISCOS (SMART) ===");
                foreach (var item in SmartList.Items)
                    lines.Add(item?.ToString() ?? "");

                Clipboard.SetText(string.Join(Environment.NewLine, lines));
            }
            catch { }
        }

        private void BtnRegresar_Click(object? sender, RoutedEventArgs e)
        {
            if (this.Owner is MainWindow main)
            {
                main.LogExternalAction("Volviendo al menú principal desde Información del sistema...");
            }
            this.Close();
        }

        private void VentanaInfoSistema_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            updateTimer?.Stop();
            cpuCounter?.Dispose();
            ramCounter?.Dispose();
            if (this.Owner is MainWindow main)
            {
                main.LogExternalAction("Volviendo al menú principal desde Información del sistema...");
            }
        }
    }
}