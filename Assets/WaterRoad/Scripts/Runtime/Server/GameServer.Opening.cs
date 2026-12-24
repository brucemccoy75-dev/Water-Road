using System.Collections.Generic;
using System.Text;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The opening: you wake a few steps from the Waking Stone, where Ruth keeps a small hut and a
    /// firepit. She tells you what she knows (which is not much, and she says so), and sends you to the
    /// stone for your welcome kit: a compass of sorts (the minimap and the compass strip), a discovery
    /// book, plain clothes, a sharpened stick, and a sealed note with your name on it. Then boars for
    /// their hides, and the compass to the village.
    ///
    /// Flags: ruth:&lt;topic&gt; = asked; kit = the welcome kit was given; compass = the HUD map and
    /// compass are on; note:held = was given the note (a bag item again since 12-24); note:read = its seal is broken (log entry, and
    /// the goal it sets: StoryTables.Captain); note:gone = destroyed;
    /// compass:edge = reached the Edge (the compass stops pointing anywhere).
    /// </summary>
    public sealed partial class GameServer
    {
        public const string RuthId = "greeter_1";

        public const string RuthWelcome = "\"Welcome. I know you're new. This stone is only ever used for new arrivals.\"";

        /// <summary>What Ruth can be asked: (topic, the reply you give, needs this topic asked first, what she says).</summary>
        static readonly (string topic, string label, string after, string says)[] RuthTopics =
        {
            ("who", "Who are you?", null,
                "\"Ruth.\" She says it like it's the one thing she's sure of. \"I ran a school office, before. Lost children, lost coats, lost parents. Here, my job is the first hour: get people calm, get them dressed, get them pointed the right way. Somebody has to sit by this stone, and I'm good at calm.\""),
            ("where", "Where are we?", null,
                "\"Nobody knows, love. Not really.\" She pokes the fire. \"People from all over started turning up here a few years back. Every age you can think of, and a few you can't. Since then we've built some settlements, done a lot of exploring, a lot of research, a lot of arguing. The river runs on ahead, east. Further up it becomes impassable. Nobody's got past it, and plenty have tried. So we all seem stuck here, going round in the same loop.\""),
            ("new", "New arrivals?", null,
                "\"You. Them.\" She nods at the people stumbling about on the bank. \"A few every day, more some days. They come up out of the water right here, by this stone, and nowhere else. Nobody wakes anywhere else first; not that I've ever heard. That's how I know you're new. Everyone who isn't has been here before.\""),
            ("cross", "Can we get across the river?", "where",
                "\"Not by swimming. The current's too strong; it throws you back at your own bank and wears you out till you go under. There's a bridge at the Ford, east of here.\" She looks at you hard. \"But don't. The other side's been taken over by the R-Cult. The Reborn, they call themselves. Mostly modern-era folk, your phones-and-cars lot, who banded together early on and found out they could do things nobody should be able to do. They think they're blessed. Some of them think they're gods.\" She pokes the fire. \"Purple robes, and eyes that shine red in the dark. They build in metal, whole houses in one piece like they grew that way; folk say they found mines over there. Skeletons walk on that bank. And some say they can raise the dead in the time between dying and waking at the stone.\" She shrugs. \"I don't know what's true. Their leader's a woman called Ezra, one of the very first to arrive, they say. I know people who went over and came back quiet.\""),
            ("death", "What happens if I die?", null,
                "\"You come back. Here, or at whichever stone you last put your hand on. It isn't always painless, and you come back weak for a while, but as far as anyone can tell it's never permanent.\" A pause. \"That's the good news. The bad news is the land's full of dangers and mysteries, and some of them will test that for you.\""),
        };

        /// <summary>The way on (the "Where Are We?" Talk step with Ruth says this too).</summary>
        public const string RuthWayOn =
            "\"When you've got your feet under you, go and put your hand on the stone. The first time, it asks you something first. Not in words. You'll see two shapes, a fighter's and a tinkerer's, and one of them will feel like yours. Take whichever you like; it doesn't argue. Then it gives you a welcome kit. Everyone gets one.\" She counts on her fingers. \"A compass, of sorts: it shows you where you are and points you where people are. A book for discovery and research, for what you find. Usually it's in a language you'd understand. Plain clothes. Something to hit things with.\" " +
            "\"And a note. Everyone gets a note, and it's personal. It's meant to guide you on here. Whatever yours says is your business, as mine was mine.\"\n\n" +
            "\"Put the things from your kit on and get a feel for your body. There are pigs and the like in the meadow past my hut. Kill a few, and keep the hides; they're worth something at the village. Once you've a feel for it, follow your compass down to the village. That's where most folks are.\"";

        /// <summary>Ruth's own greeting at her fire (her welcome first, then the words every greeter says).</summary>
        string RuthGreeting(Session s)
        {
            string tut = RuthTutorialGreeting(s);
            if (tut != null) return tut;
            bool met = Flag(s, "ruth:met") != null;
            SetFlag(s, "ruth:met", "1");
            if (!met)
                return "A woman sits on a log by a small fire outside a hut, a stack of folded cloth beside her. She is up and beside you before you've finished stumbling over.\n\n" + RuthWelcome + " " + Welcome;
            if (Flag(s, "kit") == null)
                return "Ruth looks up from the fire. \"Still here? That's all right. Ask what you like. Then the stone: your kit's waiting.\"";
            return "Ruth looks up from the fire and takes in the clothes, the stick, the way you're standing. \"Better. You look like you live here now.\"";
        }

        /// <summary>Ruth's replies: the questions you haven't asked first, then the ones you have.</summary>
        void RuthOptions(Session s, List<(string, string)> options)
        {
            var asked = new List<(string, string)>();
            foreach (var (topic, label, after, _) in RuthTopics)
            {
                if (after != null && Flag(s, "ruth:" + after) == null) continue;
                (Flag(s, "ruth:" + topic) == null ? options : asked).Add(("ruth:" + topic, label));
            }
            options.AddRange(asked);
            // The way on, once the line has moved past her (while it is her step, the gold reply says it).
            if (!(StepOf(s, StoryTables.Line) == 0)) options.Add(("ruth:now", "What should I do now?"));
            RuthStoryOptions(s, options);
        }

        bool RuthChoice(Session s, Talker t, string option)
        {
            if (t.id != RuthId || !option.StartsWith("ruth:")) return false;
            if (RuthWelcomeChoice(s, t, option)) return true;
            if (RuthStoryChoice(s, t, option)) return true;
            string topic = option.Substring(5);
            if (topic == "now")
            {
                Say(s, t, Flag(s, "kit") == null ? RuthWayOn
                    : (TutStep(s) == "hunt" ? "\"Three deer and three boar, in the meadow past the hut. Then come back to me. After that, follow your compass to the village. And read your note, if you haven't. Then do what it says, or don't.\""
                    : LineStep(s)?.item == "boar_hide" ? "\"Kill a few pigs in the meadow past the hut, keep the hides. Then follow your compass to the village. And read your note, if you haven't. Then do what it says, or don't.\""
                    : "\"Follow your compass to the village. And read your note, if you haven't. Then do what it says, or don't.\""));
                return true;
            }
            foreach (var (id, _, _, says) in RuthTopics)
            {
                if (id != topic) continue;
                SetFlag(s, "ruth:" + id, "1");
                Log($"{s.Name} asks Ruth: {id}");
                Say(s, t, says);
                return true;
            }
            return false;
        }

        // ---- Where you wake ----

        /// <summary>New arrivals wake right in front of Ruth, facing her, so the one thing to do is talk to her
        /// (Bruce 12-20). A small fan of spots in front of her, so two people starting together don't stack.
        /// Close enough for her (Talker.TalkRange 4 m), well outside the Waking Stone's reach (7 m).</summary>
        bool SpawnByRuth(out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero; rot = Quaternion.identity;
            Talker ruth = Talker.Find(RuthId);
            if (ruth == null) return false;
            Vector3 fwd = ruth.transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) return false;
            fwd.Normalize();
            float[] fan = { 0f, -22f, 22f, -40f, 40f };
            Vector3 at = ruth.transform.position + Quaternion.Euler(0, fan[nextSpawn++ % fan.Length], 0) * fwd * 2.4f;
            float g = Water.GroundY(at);
            if (float.IsNegativeInfinity(g)) return false;
            pos = new Vector3(at.x, g + 1.1f, at.z);
            Vector3 look = ruth.transform.position - pos; look.y = 0;
            rot = Quaternion.LookRotation(look.normalized);
            return true;
        }

        // ---- The welcome kit ----

        static readonly string[] KitClothes = { "cloth_shirt", "cloth_pants", "cloth_wraps" };

        /// <summary>The first time you touch a stone (or, for anyone made before the kit existed, the next time).</summary>
        void GiveWelcomeKit(Session s, Monolith m)
        {
            // A new character has no class yet: the stone asks first, and the kit follows the choice.
            if (!HasClass(s)) { OfferClass(s, m); return; }
            if (Flag(s, "kit") != null) return;
            // The kit waits in the cylinders of the stones on the bank, not under the hill: binding the
            // Cellar Stone first leaves it for the next stone you touch up top.
            if (m.underground) return;
            // The compass and the book are not bag items (Bruce 12-14): the compass turns the map and heading
            // on, the book IS the Discovery Log. The note is one (Bruce 12-23): right click it to read it.
            SetFlag(s, "compass", "1");
            SetFlag(s, "note:held", "1");
            AddItem(s, NoteItem, 1, false, keep: true);
            // Somebody who already took the dawn pile from a greeter doesn't need a second set.
            if (Flag(s, "dawnpile") == null) foreach (string item in KitClothes) AddItem(s, item, 1, false, keep: true);
            SetFlag(s, "dawnpile", "1");
            AddItem(s, "sharpened_stick", 1, false, keep: true);
            GiveSnack(s);
            // A dim candle straight into the Light slot (the Light slot lands with the bandits work; until
            // then the item doesn't exist and this does nothing).
            if (data.Item("dim_candle") != null && !ItemsOf(s).ContainsKey("eq:Light"))
            {
                ItemsOf(s)["eq:Light"] = new ItemCount("dim_candle", 1);
                ApplyGear(s);
            }
            Toast(s, "Your welcome kit");
            Tell(s, $"In the cylinder at the foot of {m.displayName} lies a bundle tied with cord: a compass of sorts, a book, plain clothes, a sharpened stick, {(s.Character.Era == "stone_age" ? "a honeyed nut cake wrapped in a leaf, still warm" : "a chocolate chip cookie in a paper napkin, still warm")}, a small flat stone that hums the way the big one does, and a sealed note with your name on it.", ChatKind.Story);
            Tell(s, "Open your bag (I) to put the clothes and the stick on. The compass is working already: your map and heading are up. The book is your Discovery Log (L). The note is in your bag too: right click it to break the seal. The small stone is a recall stone: click it, after hotbar slot 6, and it takes you back to the stone you last touched.", ChatKind.Loot);
            Log($"{s.Name} takes the welcome kit at {m.id}");
            // Set last, so the "touch the stone" step completes after the kit is in your hands.
            SetFlag(s, "kit", m.id);
            CheckPassiveSteps(s);
            SendState(s);
        }

        const string NoteItem = "sealed_note", NoteDialog = "note";

        /// <summary>Using the note reads it; an old compass or book still in a bag (characters made before 12-14) is tidied away.</summary>
        bool UseKitItem(Session s, ItemDef d)
        {
            if (d.id == NoteItem) { ReadNote(s); return true; }
            if (d.id != "discovery_book" && d.id != "stone_compass") return false;
            TidyKit(s);
            SendState(s);
            return true;
        }

        static readonly string[] OldKitItems = { "stone_compass", "discovery_book" };

        /// <summary>Characters made before 12-14 carry the compass and book as bag items: take them out of the
        /// bag. Between then and 12-24 the note was kept in the log only: put it back in the bag.</summary>
        void TidyKit(Session s)
        {
            foreach (string id in OldKitItems)
            {
                int n = CountItem(s, id);
                if (n <= 0) continue;
                RemoveItem(s, id, n);
                if (id == "stone_compass") SetFlag(s, "compass", "1");
            }
            bool has = CountItem(s, NoteItem) > 0;
            if (has && Flag(s, "note:held") == null) SetFlag(s, "note:held", "1");
            if (!has && Flag(s, "note:held") != null && Flag(s, "note:gone") == null) AddItem(s, NoteItem, 1, false, keep: true);
            if (Flag(s, "note:read") != null) StartCaptain(s, true);
        }

        public const string NoteText = "\"You are different. You are special. Find the source of the river, and find the captain. He should be waiting for you. Destroy this note.\"";

        /// <summary>The note in your hand: its words, and whether to do the last thing it says.</summary>
        void ReadNote(Session s)
        {
            if (Flag(s, "note:held") == null) SetFlag(s, "note:held", "1");
            NoteAction(s, "read");
            var sb = new System.Text.StringBuilder($"Folded small. On the outside, in a hand you don't know: {s.Name}.\n\n{NoteText}");
            AppendOptions(s, NoteDialog, sb, new[] { ("note:destroy", "Tear it up, as it says."), ("bye", "Keep it.") });
            s.Actions.TargetDialog(s.Conn, $"{NoteDialog}|The note", sb.ToString());
        }

        bool NoteChoice(Session s, string talker, string option)
        {
            if (talker != NoteDialog) return false;
            if (option == "note:destroy") NoteAction(s, "destroy");
            return true;
        }

        /// <summary>What the note asks for stays in the log until there is an answer (Bruce 12-24): the captain, and the source.</summary>
        void StartCaptain(Session s, bool quiet = false)
        {
            if (!StartQuest(s, StoryTables.Captain, quiet)) return;
            if (Flag(s, "slip:x:ezra_note") != null) { AskedAboutCaptain(s); EzraOnTheCaptain(s); }
        }

        void AskedAboutCaptain(Session s) => CaptainStep(s, 0);

        void EzraOnTheCaptain(Session s) { CaptainStep(s, 0); CaptainStep(s, 1); }

        void CaptainStep(Session s, int step)
        {
            if (StepOf(s, StoryTables.Captain) == step) CompleteStep(s, StoryTables.Quest(StoryTables.Captain), false);
        }

        /// <summary>The note's actions: "read" breaks the seal (and writes it into the log),
        /// "destroy" tears it up. The words stay in the log either way.</summary>
        void NoteAction(Session s, string what)
        {
            if (Flag(s, "note:held") == null || Flag(s, "note:gone") != null) return;
            if (what == "read")
            {
                if (Flag(s, "note:read") != null) return;
                SetFlag(s, "note:read", "1");
                Toast(s, "\"Find the source of the river, and find the captain.\"");
                Tell(s, "Noted in your Discovery Log: the sealed note.", ChatKind.Story);
                StartCaptain(s);
                Log($"{s.Name} reads the note");
            }
            else if (what == "destroy")
            {
                SetFlag(s, "note:gone", "1");
                RemoveItem(s, NoteItem, CountItem(s, NoteItem));
                if (Flag(s, "note:read") == null) { SetFlag(s, "note:read", "1"); StartCaptain(s); }
                Tell(s, "You tear the note into small pieces and let the river have them. The words stay with you anyway.", ChatKind.Story);
                Log($"{s.Name} destroys the note");
            }
            SendState(s);
        }

        // ---- The compass ----

        /// <summary>The map and compass are on, and where the needle points: the village (the Ford) until
        /// you have got there, then the Edge until you have seen it, then nowhere.</summary>
        void FillViewOpening(Session s, PlayerView v)
        {
            v.compass = Flag(s, "compass") != null;
            v.noteHeld = Flag(s, "note:held") != null && Flag(s, "note:gone") == null;
            v.noteRead = Flag(s, "note:read") != null;
            if (v.noteRead)
                v.log.Add(new PlayerView.LogEntry { id = "note", kind = "note", title = "The sealed note", source = v.noteHeld ? "Carried" : "Destroyed",
                    text = $"Folded small and sealed. On the outside, in a hand you don't know: {s.Name}. Inside: {NoteText}", done = true });
            FillViewTutorial(s, v);
            FillViewBridges(s, v);
            v.compassLabel = "";
            if (!v.compass) return;
            string target = null;
            if (!QuestDone(s, StoryTables.Line)) { target = "ford_hamlet"; v.compassLabel = "Village"; }
            else if (Flag(s, "compass:edge") == null) { target = "village_hearth"; v.compassLabel = "The Edge"; }
            WorldMarker mk = target != null ? WorldMarker.Find(target) : null;
            v.hasCompassTarget = mk != null;
            if (mk != null) v.compassTarget = mk.transform.position;
        }

        float nextCompassTick;

        void CompassTick()
        {
            if (Time.time < nextCompassTick) return;
            nextCompassTick = Time.time + 2f;
            WorldMarker edge = WorldMarker.Find("village_hearth");
            if (edge == null) return;
            foreach (Session s in Playing)
            {
                if (s.Character == null || Flag(s, "compass:edge") != null || !QuestDone(s, StoryTables.Line)) continue;
                if (Flat(edge.transform.position - s.Player.transform.position) > 40f) continue;
                SetFlag(s, "compass:edge", "1");
                SendState(s);
            }
        }
    }
}
