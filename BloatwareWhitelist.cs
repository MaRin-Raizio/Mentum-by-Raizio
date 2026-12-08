using System;
using System.Collections.Generic;
using System.Linq;

namespace MentumLauncher
{
	public static class BloatwareWhitelist
	{
		public static readonly HashSet<string> CriticalPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"Microsoft.WindowsStore", "Microsoft.StorePurchaseApp", "Microsoft.DesktopAppInstaller", "Microsoft.Windows.AppRep.ChxApp",
			"Microsoft.SecHealthUI", "Microsoft.Windows.ShellExperienceHost", "windows.immersivecontrolpanel", "Microsoft.AAD.BrokerPlugin",
			"Microsoft.AccountsControl", "Microsoft.LockApp", "Microsoft.WindowsAppRuntime", "Microsoft.VCLibs",
			"Microsoft.NET.Native.Framework", "Microsoft.NET.Native.Runtime", "Microsoft.UI.Xaml", "Microsoft.Windows.ContentDeliveryManager",
			"Microsoft.Windows.CloudExperienceHost", "Microsoft.Windows.StartMenuExperienceHost", "Microsoft.Windows.Search", "Microsoft.Windows.Cortana",
			"Microsoft.WebMediaExtensions", "Microsoft.WebpImageExtension", "Microsoft.HEIFImageExtension", "Microsoft.HEVCVideoExtensions",
			"Microsoft.UpdateHealthTools", "Microsoft.WindowsAppRuntime.Singleton"
		};

		public static readonly HashSet<string> CautionPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"Microsoft.WindowsCalculator", "Microsoft.Paint", "Microsoft.WindowsNotepad", "Microsoft.ScreenSketch",
			"Microsoft.WindowsCamera", "Microsoft.Windows.Photos", "Microsoft.WindowsSoundRecorder", "MSTeams",
			"Microsoft.YourPhone", "MicrosoftWindows.Client.WebExperience"
		};

		// 🎯 LISTA PRECISA DE BLOATWARE DE MICROSOFT (Relleno real)
		public static readonly HashSet<string> KnownBloatware = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"Microsoft.BingNews", "Microsoft.BingWeather", "Microsoft.BingFinance", "Microsoft.BingSports",
			"Microsoft.GetHelp", "Microsoft.Getstarted", "Microsoft.MicrosoftOfficeHub", "Microsoft.MicrosoftSolitaireCollection",
			"Microsoft.MicrosoftStickyNotes", "Microsoft.People", "Microsoft.SkypeApp", "Microsoft.WindowsFeedbackHub",
			"Microsoft.WindowsMaps", "Microsoft.ZuneVideo", "Microsoft.ZuneMusic", "Microsoft.XboxApp",
			"Microsoft.XboxGameOverlay", "Microsoft.XboxGamingOverlay", "Microsoft.XboxIdentityProvider", "Microsoft.XboxSpeechToTextOverlay",
			"Microsoft.549981C3F5F10", // Cortana
            "Microsoft.Todos", "Clipchamp.Clipchamp", "Microsoft.MicrosoftJournal", "Microsoft.GamingApp"
		};

		public static bool IsCritical(string packageName)
		{
			if (string.IsNullOrWhiteSpace(packageName)) return false;
			return CriticalPackages.Any(p => packageName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		public static bool IsCaution(string packageName)
		{
			if (string.IsNullOrWhiteSpace(packageName)) return false;
			return CautionPackages.Any(p => packageName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		public static bool IsBloatware(string packageName)
		{
			if (string.IsNullOrWhiteSpace(packageName)) return false;
			return KnownBloatware.Any(p => packageName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
		}
	}
}