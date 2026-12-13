using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WaterRoad.Server
{
    /// <summary>
    /// Questions you have already asked. Picking a plain question ("Who are you?", Ruth's topics,
    /// Ezra's who/what) is remembered per character, and the next time that person's replies are
    /// sent the question comes back marked as asked (the client grays it and moves it below the new
    /// ones). It can still be picked to hear the answer again.
    ///
    /// Only questions whose answer never changes are marked, so nothing is hidden by the gray: quest
    /// replies, trades, jobs, choices with consequences and Back/Goodbye never are. New plain
    /// questions should use an "ask:" id to get this for free.
    ///
    /// Wire format: an option line "@~id label" is an asked one ("@id label" otherwise).
    /// Flags: asked:&lt;talker&gt;/&lt;option&gt; = 1 (Ruth's older ruth:&lt;topic&gt; flags count too).
    /// </summary>
    public sealed partial class GameServer
    {
        public sealed partial class Session
        {
            /// <summary>The talker and option ids of the last dialog sent, so only real choices are remembered.</summary>
            public string OfferedTalker;
            public readonly HashSet<string> Offered = new HashSet<string>();
        }

        static readonly HashSet<string> RereadableExact = new HashSet<string> { "ezra:who", "ezra:what_are" };

        /// <summary>A plain question whose answer is the same every time.</summary>
        static bool Rereadable(string option) =>
            option.StartsWith("ask:") || (option.StartsWith("ruth:") && option != "ruth:now") || RereadableExact.Contains(option);

        static string AskedKey(string talker, string option) => "asked:" + talker + "/" + option;

        static bool Asked(Session s, string talker, string option) =>
            Rereadable(option) && (Flag(s, AskedKey(talker, option)) != null || (option.StartsWith("ruth:") && Flag(s, option) != null));

        /// <summary>Remember a picked question, if it was really offered by this talker.</summary>
        void NoteAsked(Session s, string talker, string option)
        {
            if (s?.Character == null || talker == null || option == null) return;
            if (s.OfferedTalker != talker || !s.Offered.Contains(option) || !Rereadable(option)) return;
            if (Flag(s, AskedKey(talker, option)) != null) return;
            SetFlag(s, AskedKey(talker, option), "1");
        }

        /// <summary>The option lines of a dialog: new questions first, asked ones after them (marked), the way out last.</summary>
        void AppendOptions(Session s, string talker, StringBuilder sb, IEnumerable<(string id, string label)> options)
        {
            s.OfferedTalker = talker;
            s.Offered.Clear();
            var list = options.ToList();
            int Order((string id, string label) o) => o.id == "back" || o.id == "bye" ? 2 : Asked(s, talker, o.id) ? 1 : 0;
            foreach (var o in list.Select((o, i) => (o, i)).OrderBy(x => Order(x.o)).ThenBy(x => x.i).Select(x => x.o))
            {
                s.Offered.Add(o.id);
                sb.Append(Asked(s, talker, o.id) ? $"\n@~{o.id} {o.label}" : $"\n@{o.id} {o.label}");
            }
        }
    }
}
