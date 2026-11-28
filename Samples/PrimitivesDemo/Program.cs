using DigitalRiseModel.Samples;

namespace PrimitivesDemo;

internal static class Program
{
	[STAThread]
	private static int Main(string[] args)
	{
		if (!CommandLineOptions.TryParse(args, out CommandLineOptions? options, out string? error))
		{
			Console.Error.WriteLine(error);
			CommandLineOptions.PrintUsage();
			return 1;
		}

		if (options!.HelpRequested)
		{
			CommandLineOptions.PrintUsage();
			return 0;
		}

		using var game = new PrimitivesGame(options);
		game.Run();
		return 0;
	}
}
