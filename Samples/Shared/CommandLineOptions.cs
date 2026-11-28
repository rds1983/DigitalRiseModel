namespace DigitalRiseModel.Samples;

/// <summary>
/// Options parsed from the sample's command line. All samples accept the screenshot options;
/// camera options only apply to samples that expose a camera.
/// </summary>
internal sealed class CommandLineOptions
{
	/// <summary>
	/// Gets the path to write a screenshot to. When set, the sample renders
	/// <see cref="ScreenshotFrame"/> frames, saves the image and exits.
	/// </summary>
	public string? ScreenshotPath { get; private init; }

	/// <summary>
	/// Gets the zero-based frame index whose contents are saved. Defaults to 10, which gives
	/// the scene a few frames to settle before capture.
	/// </summary>
	public int ScreenshotFrame { get; private init; } = 10;

	/// <summary>
	/// Gets the initial camera yaw in radians, when specified.
	/// </summary>
	public float? Yaw { get; private init; }

	/// <summary>
	/// Gets the initial camera pitch in radians, when specified.
	/// </summary>
	public float? Pitch { get; private init; }

	/// <summary>
	/// Gets the initial camera distance as a multiple of the scene radius, when specified.
	/// </summary>
	public float? CameraDistanceScale { get; private init; }

	/// <summary>
	/// Gets a value indicating whether usage should be printed instead of running.
	/// </summary>
	public bool HelpRequested { get; private init; }

	/// <summary>
	/// Parses the command line.
	/// </summary>
	/// <param name="args">The raw arguments.</param>
	/// <param name="options">The parsed options, or <see langword="null"/> on a parse error.</param>
	/// <param name="error">The error message, or <see langword="null"/> when parsing succeeded.</param>
	/// <returns><see langword="true"/> if the arguments parsed; otherwise, <see langword="false"/>.</returns>
	public static bool TryParse(
		string[] args,
		out CommandLineOptions? options,
		out string? error)
	{
		options = null;
		error = null;

		string? screenshotPath = null;
		int screenshotFrame = 10;
		float? yaw = null;
		float? pitch = null;
		float? distance = null;
		bool help = false;

		for (int i = 0; i < args.Length; i++)
		{
			string arg = args[i];

			switch (arg)
			{
				case "--help":
				case "-h":
					help = true;
					break;

				case "--screenshot":
					if (++i >= args.Length)
					{
						error = "--screenshot requires a file path.";
						return false;
					}

					screenshotPath = args[i];
					break;

				case "--frame":
					if (++i >= args.Length
						|| !int.TryParse(args[i], out screenshotFrame)
						|| screenshotFrame < 0)
					{
						error = "--frame requires a non-negative frame index.";
						return false;
					}

					break;

				case "--yaw":
					if (++i >= args.Length || !TryParseFloat(args[i], out float yawValue))
					{
						error = "--yaw requires a number in radians.";
						return false;
					}

					yaw = yawValue;
					break;

				case "--pitch":
					if (++i >= args.Length || !TryParseFloat(args[i], out float pitchValue))
					{
						error = "--pitch requires a number in radians.";
						return false;
					}

					pitch = pitchValue;
					break;

				case "--distance":
					if (++i >= args.Length || !TryParseFloat(args[i], out float distanceValue))
					{
						error = "--distance requires a number.";
						return false;
					}

					distance = distanceValue;
					break;

				default:
					error = $"Unknown argument: {arg}";
					return false;
			}
		}

		options = new CommandLineOptions
		{
			ScreenshotPath = screenshotPath,
			ScreenshotFrame = screenshotFrame,
			Yaw = yaw,
			Pitch = pitch,
			CameraDistanceScale = distance,
			HelpRequested = help
		};
		return true;
	}

	/// <summary>
	/// Writes the usage summary to standard error.
	/// </summary>
	public static void PrintUsage()
	{
		Console.Error.WriteLine(
			"Usage: [options]\n" +
			"  --screenshot <file>  Render, save a PNG and exit.\n" +
			"  --frame <n>          Frame index to capture with --screenshot (default 10).\n" +
			"  --yaw <radians>      Initial camera yaw.\n" +
			"  --pitch <radians>    Initial camera pitch.\n" +
			"  --distance <scale>   Initial camera distance as a multiple of the scene radius.\n" +
			"  --help               Show this message.");
	}

	private static bool TryParseFloat(string value, out float result)
	{
		return float.TryParse(
			value,
			System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture,
			out result);
	}
}
