namespace RyzenPboStudio.CurveShaper;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var analyzer = new AnalyzerForm(new StudioPipe(), args.Contains("--offline"));
        if (args.Contains("--coverage")) analyzer.Shown += (_, _) => analyzer.BeginInvoke(analyzer.ShowCoverage);
        Application.Run(analyzer);
    }
}
