using DigitalRiseModel.Viewer.Graphics.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace DigitalRiseModel.Viewer.Graphics.PostProcessing;

/// <summary>
/// Owns the HDR scene target and the resolve pass with ACES tone mapping and gamma output.
/// </summary>
internal sealed class PostProcessor : IDisposable
{
	private readonly GraphicsDevice _device;
	private readonly Effect _effect;
	private readonly VertexBuffer _vertexBuffer;
	private readonly EffectParameter _gamma;
	private readonly EffectParameter _texelSize;
	private readonly EffectParameter _debugView;
	private readonly EffectParameter _tonemap;
	private readonly EffectParameter? _sceneTexture;

	private RenderTarget2D? _sceneTarget;
	private RenderTarget2D? _ldrTarget;
	private int _width;
	private int _height;
	private int _debugViewValue;
	private bool _fxaaEnabled;

	public PostProcessor(GraphicsDevice device, ContentManager content)
	{
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(content);

		_device = device;
		_effect = content.Load<Effect>("Shaders/PostProcess");
		_gamma = _effect.Parameters["Gamma"];
		_texelSize = _effect.Parameters["TexelSize"];
		_debugView = _effect.Parameters["DebugView"];
		_tonemap = _effect.Parameters["Tonemap"];
		_sceneTexture = FindTextureParameter(_effect, "SceneTexture");

		_vertexBuffer = new VertexBuffer(
			device,
			VertexPositionTexture.VertexDeclaration,
			4,
			BufferUsage.WriteOnly);
		_vertexBuffer.SetData(
		[
			new VertexPositionTexture(new Vector3(-1f, 1f, 0f), new Vector2(0f, 0f)),
			new VertexPositionTexture(new Vector3(1f, 1f, 0f), new Vector2(1f, 0f)),
			new VertexPositionTexture(new Vector3(-1f, -1f, 0f), new Vector2(0f, 1f)),
			new VertexPositionTexture(new Vector3(1f, -1f, 0f), new Vector2(1f, 1f))
		]);
	}

	public RenderTarget2D SceneTarget =>
		_sceneTarget ?? throw new InvalidOperationException(
			"The post processor has no scene target; call EnsureSize first.");

	public void EnsureSize(int width, int height)
	{
		if (width <= 0 || height <= 0)
		{
			throw new ArgumentOutOfRangeException(
				nameof(width),
				"The scene target size must be positive.");
		}

		if (_sceneTarget is not null && _width == width && _height == height)
		{
			return;
		}

		DisposeTargets();

		_sceneTarget = CreateTarget(
			width,
			height,
			DepthFormat.Depth24,
			SurfaceFormat.HalfVector4);
		_ldrTarget = CreateTarget(
			width,
			height,
			DepthFormat.None,
			SurfaceFormat.Color);
		_width = width;
		_height = height;
	}

	public void SetSettings(ShaderSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		_gamma.SetValue(settings.Gamma);
		_debugView.SetValue((int)settings.DebugView);
		_tonemap.SetValue(settings.EnableTonemap ? 1 : 0);
		_debugViewValue = (int)settings.DebugView;
		_fxaaEnabled = settings.EnableFxaa;
	}

	/// <summary>
	/// Resolves the scene target to the back buffer. The caller owns and restores
	/// device state and render targets.
	/// </summary>
	public void Draw(RenderStatistics statistics)
	{
		ArgumentNullException.ThrowIfNull(statistics);

		_sceneTexture?.SetValue(SceneTarget);

		bool useFxaa = _fxaaEnabled && _debugViewValue == 0;

		if (useFxaa)
		{
			RenderTarget2D ldrTarget = _ldrTarget
				?? throw new InvalidOperationException(
					"The post processor has no LDR target; call EnsureSize first.");
			DrawPass(statistics, ldrTarget, "Composite", SceneTarget, Vector2.Zero);
			DrawPass(
				statistics,
				null,
				"Fxaa",
				ldrTarget,
				GetTexelSize(ldrTarget));
		}
		else
		{
			// Without FXAA the composite can resolve directly to the back buffer,
			// avoiding an extra full-screen copy pass.
			DrawPass(statistics, null, "Composite", SceneTarget, Vector2.Zero);
		}
	}

	public void Dispose()
	{
		DisposeTargets();
		_vertexBuffer.Dispose();
	}

	private void DrawPass(
		RenderStatistics statistics,
		RenderTarget2D? target,
		string technique,
		Texture2D source,
		Vector2 texelSize)
	{
		_device.SetRenderTarget(target);
		_device.Viewport = target is null
			? new Viewport(0, 0, _width, _height)
			: new Viewport(0, 0, target.Width, target.Height);
		_device.BlendState = BlendState.Opaque;
		_device.DepthStencilState = DepthStencilState.None;
		_device.RasterizerState = RasterizerState.CullNone;
		_device.SamplerStates[0] = SamplerState.LinearClamp;
		_device.SetVertexBuffer(_vertexBuffer);

		_sceneTexture?.SetValue(source);
		_texelSize.SetValue(texelSize);

		_effect.CurrentTechnique = _effect.Techniques[technique];

		foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
		{
			pass.Apply();
			_device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
			statistics.AddDrawCall();
		}
	}

	private RenderTarget2D CreateTarget(
		int width,
		int height,
		DepthFormat depthFormat,
		SurfaceFormat surfaceFormat)
	{
		return new RenderTarget2D(
			_device,
			width,
			height,
			false,
			surfaceFormat,
			depthFormat,
			0,
			RenderTargetUsage.PreserveContents);
	}

	private static Vector2 GetTexelSize(Texture2D texture)
	{
		return new Vector2(1f / texture.Width, 1f / texture.Height);
	}

	private void DisposeTargets()
	{
		_sceneTarget?.Dispose();
		_ldrTarget?.Dispose();
		_sceneTarget = null;
		_ldrTarget = null;
	}

	private static EffectParameter? FindTextureParameter(
		Effect effect,
		string textureName)
	{
		foreach (EffectParameter parameter in effect.Parameters)
		{
			if (parameter.ParameterType == EffectParameterType.Texture2D
				&& parameter.Name.EndsWith(textureName, StringComparison.Ordinal))
			{
				return parameter;
			}
		}

		return null;
	}
}
