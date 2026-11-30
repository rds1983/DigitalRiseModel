using DigitalRiseModel.Viewer.Graphics.Shaders;
using Myra.Graphics2D.UI;

namespace DigitalRiseModel.Viewer.UI
{
	internal partial class GraphicsSettingsPanel
	{
		private readonly ShaderSettings _settings;

		public GraphicsSettingsPanel(ShaderSettings settings)
		{
			ArgumentNullException.ThrowIfNull(settings);

			_settings = settings;
			BuildUI();

			_gammaSlider.Minimum = 1f;
			_gammaSlider.Maximum = MathF.Max(3f, settings.Gamma);
			_fxaaCheck.IsChecked = settings.EnableFxaa;
			_tonemapCheck.IsChecked = settings.EnableTonemap;
			_gammaSlider.Value = settings.Gamma;
			_boundingSpheresCheck.IsChecked = settings.ShowBoundingSpheres;
			_skeletonCheck.IsChecked = settings.ShowSkeleton;
			UpdateLabels();

			_fxaaCheck.IsCheckedChanged += (_, _) =>
				_settings.EnableFxaa = _fxaaCheck.IsChecked;
			_tonemapCheck.IsCheckedChanged += (_, _) =>
				_settings.EnableTonemap = _tonemapCheck.IsChecked;
			_gammaSlider.ValueChangedByUser += (_, args) =>
				SetGamma(args.NewValue);
			_boundingSpheresCheck.IsCheckedChanged += (_, _) =>
				_settings.ShowBoundingSpheres = _boundingSpheresCheck.IsChecked;
			_skeletonCheck.IsCheckedChanged += (_, _) =>
				_settings.ShowSkeleton = _skeletonCheck.IsChecked;
		}

		private void SetGamma(float value)
		{
			_settings.Gamma = value;
			UpdateLabels();
		}

		private void UpdateLabels()
		{
			_gammaLabel.Text = FormattableString.Invariant(
				$"{_settings.Gamma:F2}");
		}
	}
}
