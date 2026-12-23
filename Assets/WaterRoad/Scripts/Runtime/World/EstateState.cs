using WaterRoad.Data;

namespace WaterRoad.World
{
    /// <summary>What this character has done on the estate (PlayerView.estate, from their flags).</summary>
    public static class EstateState
    {
        public const string Walk = "walk", Undertaker = "undertaker", Static = "static";
        public static bool Has(string what) => PlayerView.Current.estate != null && PlayerView.Current.estate.Contains(what);
    }
}
