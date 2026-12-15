using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The dungeon crawl's tally (GameServer.Crawl): top centre, under the compass (the target frame steps down beneath it), only while you are
    /// in a crawl and under the hill. "CRAWL  12 / 30  ·  40%", a bar, the time it has run and the crawlers' deaths.
    /// </summary>
    public sealed partial class Hud
    {
        VisualElement crawlBox;
        Label crawlTitle, crawlTime;
        HBar crawlBar;

        void BuildCrawl(VisualElement parent)
        {
            crawlBox = E(parent, "crawl glass");
            var head = E(crawlBox, "crawl-head");
            crawlTitle = L(head, "crawl-title", "CRAWL");
            crawlTime = L(head, "crawl-time");
            crawlBar = new HBar(crawlBox, "fill-crawl");
            crawlBox.style.display = DisplayStyle.None;
        }

        void UpdateCrawl(PlayerCharacter me)
        {
            if (crawlBox == null) return;
            PlayerView v = PlayerView.Current;
            bool show = v.crawl && v.crawlTotal > 0 && DungeonLayout.Inside(me.transform.position);
            crawlBox.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            // The target frame shares the top centre: it steps down under the tally while one shows.
            targetFrame?.EnableInClassList("under-crawl", show);
            if (!show) return;
            float frac = (float)v.crawlKilled / v.crawlTotal;
            int pct = Mathf.FloorToInt(frac * 100f);
            crawlTitle.text = v.crawlCleared ? "CRAWL CLEARED" : "CRAWL";
            crawlBar.Set(frac, $"{v.crawlKilled} / {v.crawlTotal}  ·  {pct}%");
            int secs = Mathf.Max(0, Mathf.RoundToInt(v.crawlSeconds + (v.crawlCleared ? 0f : Time.time - v.receivedAt)));
            crawlTime.text = $"{secs / 60}:{secs % 60:00}" + (v.crawlDeaths > 0 ? $"   {v.crawlDeaths} {(v.crawlDeaths == 1 ? "death" : "deaths")}" : "");
        }
    }
}
