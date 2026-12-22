namespace Stressor.Core;

internal static class LoadModeSchedulers
{
    private static readonly GentlePacingLoadModeScheduler GentlePacing = new();
    private static readonly FixedRateLoadModeScheduler FixedRate = new();
    private static readonly BatchLoadModeScheduler Batch = new();

    public static ILoadModeScheduler For(LoadMode load) =>
        load switch
        {
            LoadMode.GentlePacing => GentlePacing,
            LoadMode.FixedRate => FixedRate,
            LoadMode.Batch => Batch,
            _ => throw new ArgumentOutOfRangeException(nameof(load), load, "Unsupported load mode."),
        };
}
