namespace DigitalRiseModel.Viewer.Graphics.Shaders;

internal sealed class ShaderSettings
{
	public ShaderDebugView DebugView { get; set; }

	public float Gamma { get; set; } = 2.2f;

	/// <summary>
	/// Gets or sets whether FXAA is applied to the shaded output.
	/// </summary>
	public bool EnableFxaa { get; set; } = true;

	/// <summary>
	/// Gets or sets whether the shaded output is tone mapped with the ACES curve. Disabling it
	/// leaves the linear HDR values, which clip at 1.0 after gamma.
	/// </summary>
	public bool EnableTonemap { get; set; } = true;

	/// <summary>
	/// Gets or sets whether mesh part bounding spheres are drawn as wireframes.
	/// </summary>
	public bool ShowBoundingSpheres { get; set; }

	/// <summary>
	/// Gets or sets whether the bone hierarchy is drawn as a skeleton overlay.
	/// </summary>
	public bool ShowSkeleton { get; set; }
}
