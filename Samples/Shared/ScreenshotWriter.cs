using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DigitalRiseModel.Samples;

/// <summary>
/// Saves the current back buffer to a PNG file.
/// </summary>
internal static class ScreenshotWriter
{
	/// <summary>
	/// Reads the back buffer and writes it to <paramref name="path"/>, creating any missing
	/// directories.
	/// </summary>
	/// <param name="graphicsDevice">The device whose back buffer is captured.</param>
	/// <param name="path">The destination file path.</param>
	/// <exception cref="ArgumentNullException">
	/// <paramref name="graphicsDevice"/> or <paramref name="path"/> is <see langword="null"/>.
	/// </exception>
	public static void Save(GraphicsDevice graphicsDevice, string path)
	{
		ArgumentNullException.ThrowIfNull(graphicsDevice);
		ArgumentNullException.ThrowIfNull(path);

		int width = graphicsDevice.PresentationParameters.BackBufferWidth;
		int height = graphicsDevice.PresentationParameters.BackBufferHeight;
		var pixels = new Color[width * height];
		graphicsDevice.GetBackBufferData(pixels);

		using var texture = new Texture2D(graphicsDevice, width, height);
		texture.SetData(pixels);

		string fullPath = Path.GetFullPath(path);
		string? directory = Path.GetDirectoryName(fullPath);

		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		using FileStream stream = File.Create(fullPath);
		texture.SaveAsPng(stream, width, height);
	}
}
