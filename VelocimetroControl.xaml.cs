using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MentumLauncher
{
	public partial class VelocimetroControl : UserControl
	{
		private const double CenterX = 240;
		private const double CenterY = 315;
		private const double Radius = 205;

		private double _maxMbps = 100;
		private string _phase = "";

		public VelocimetroControl()
		{
			InitializeComponent();
			DrawTicks();
		}

		private void DrawTicks()
		{
			TicksLayer.Children.Clear();
			const int totalTicks = 10;

			for (int i = 0; i <= totalTicks; i++)
			{
				double fraction = (double)i / totalTicks;
				double angleDeg = 180 + 180 * fraction;
				double rad = angleDeg * Math.PI / 180.0;

				bool isMajor = (i == 0 || i == 5 || i == 10);
				double innerR = Radius + 18;
				double outerR = Radius + (isMajor ? 30 : 24);

				var line = new Line
				{
					X1 = CenterX + innerR * Math.Cos(rad),
					Y1 = CenterY + innerR * Math.Sin(rad),
					X2 = CenterX + outerR * Math.Cos(rad),
					Y2 = CenterY + outerR * Math.Sin(rad),
					StrokeThickness = isMajor ? 2.5 : 1.5
				};
				line.SetResourceReference(Shape.StrokeProperty, "ThemeBorderSubtle");
				TicksLayer.Children.Add(line);
			}
		}

		/// <summary>Reinicio completo: escala a 100, aguja a 0, número a 0.</summary>
		public void ResetFull()
		{
			_maxMbps = 100;
			MinLabel.Text = "0";
			MaxLabel.Text = "100";
			ValueText.Text = "0.0";
			SetNeedleAngle(-90);
			UpdateArc(0);
		}

		/// <summary>Solo reinicia la aguja y el arco (mantiene la escala).</summary>
		public void ResetNeedle()
		{
			ValueText.Text = "0.0";
			SetNeedleAngle(-90);
			UpdateArc(0);
		}

		/// <summary>Cambia la fase y el color del arco, aguja y número.</summary>
		public void SetPhase(string phase)
		{
			if (_phase == phase) return;
			_phase = phase;

			string colorKey = phase switch
			{
				"Descarga" => "ThemeProgressBlue",
				"Subida" => "ThemeBtnAmberFg",
				_ => "ThemeProgressBlue"
			};

			ProgressArc.SetResourceReference(Shape.StrokeProperty, colorKey);
			Needle.SetResourceReference(Shape.StrokeProperty, colorKey);
			PivotDot.SetResourceReference(Shape.FillProperty, colorKey);
			ValueText.SetResourceReference(TextBlock.ForegroundProperty, colorKey);
			PhaseText.Text = phase;
		}

		/// <summary>Actualiza el valor actual (Mbps).</summary>
		public void SetValue(double mbps)
		{
			if (mbps > _maxMbps)
			{
				if (_maxMbps < 500) _maxMbps = 500;
				else if (_maxMbps < 1000) _maxMbps = 1000;
				MaxLabel.Text = _maxMbps.ToString();
			}

			double fraction = Math.Min(mbps / _maxMbps, 1.0);
			SetNeedleAngle(-90 + 180 * fraction);
			UpdateArc(fraction);
			ValueText.Text = mbps.ToString("F1");
		}

		private void SetNeedleAngle(double angle)
		{
			var anim = new DoubleAnimation(angle, TimeSpan.FromMilliseconds(280))
			{
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
			};
			NeedleRotate.BeginAnimation(RotateTransform.AngleProperty, anim);
		}

		private void UpdateArc(double fraction)
		{
			fraction = Math.Clamp(fraction, 0, 1);
			double endAngle = 180 + 180 * fraction;
			double rad = endAngle * Math.PI / 180;
			double endX = CenterX + Radius * Math.Cos(rad);
			double endY = CenterY + Radius * Math.Sin(rad);

			if (ArcSeg != null)
				ArcSeg.Point = new Point(endX, endY);
		}
	}
}