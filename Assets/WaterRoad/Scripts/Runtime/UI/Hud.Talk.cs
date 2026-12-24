using System.Text;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Talking to someone: their painted face (Icons/Faces/&lt;talker id&gt;), or without one a talkPortrait
    /// (a live picture of the person, taken by a small camera), and
    /// name on the left, what they say in large type on the right (speech bright, narration soft,
    /// written out quickly), and the replies as a numbered list underneath. Keys 1-6 or a click
    /// pick a reply; every person has standing replies (who are you, what is this place, what
    /// should I be doing, goodbye) besides whatever the story adds.
    /// </summary>
    public sealed partial class Hud
    {
        float dialogShownAt;
        RenderTexture talkPortrait;
        Camera portraitCam;
        string dialogRich, dialogRichOf;
        int dialogPlainLength;

        /// <summary>Speech (inside double quotes) bright, the narration around it soft and italic.</summary>
        static string Voice(string text, out int plain)
        {
            var sb = new StringBuilder();
            bool quote = false;
            plain = 0;
            sb.Append("<color=#D8CCB4><i>");
            foreach (char ch in text)
            {
                if (ch == '"')
                {
                    if (!quote) sb.Append("</i></color><color=#F4EAD8>“");
                    else sb.Append("”</color><color=#D8CCB4><i>");
                    quote = !quote;
                }
                else sb.Append(ch);
                plain++;
            }
            sb.Append(quote ? "</color>" : "</i></color>");
            return sb.ToString();
        }

        /// <summary>The first n visible characters of rich text, with any open tags closed.</summary>
        static string Reveal(string rich, int n)
        {
            var sb = new StringBuilder();
            var open = new System.Collections.Generic.Stack<string>();
            int shown = 0;
            for (int i = 0; i < rich.Length && shown < n; i++)
            {
                if (rich[i] == '<')
                {
                    int end = rich.IndexOf('>', i);
                    if (end > 0)
                    {
                        string tag = rich.Substring(i + 1, end - i - 1);
                        if (tag.StartsWith("/")) { if (open.Count > 0) open.Pop(); }
                        else open.Push(tag.Split('=')[0]);
                        sb.Append(rich, i, end - i + 1);
                        i = end;
                        continue;
                    }
                }
                sb.Append(rich[i]);
                shown++;
            }
            while (open.Count > 0) sb.Append("</").Append(open.Pop()).Append('>');
            return sb.ToString();
        }

        void TakePortrait()
        {
            // A talker in the world, or a fighter you can talk to (Ezra: "npc:ezra"), which is no Talker.
            Component t = Talker.Find(dialogTalker);
            if (t == null) t = Interactables.Find(dialogTalker) as NpcTalk;
            if (t == null) return;
            if (talkPortrait == null) { talkPortrait = new RenderTexture(320, 320, 16) { name = "Portrait", antiAliasing = 4 }; }
            if (portraitCam == null)
            {
                var go = new GameObject("Portrait Camera");
                go.transform.SetParent(transform, false);
                portraitCam = go.AddComponent<Camera>();
                portraitCam.enabled = false;
                portraitCam.clearFlags = CameraClearFlags.SolidColor;
                portraitCam.backgroundColor = new Color(0.16f, 0.13f, 0.11f, 1f);
                portraitCam.fieldOfView = 26f;
                portraitCam.nearClipPlane = 0.2f;
                portraitCam.farClipPlane = 6f;     // the person and nothing behind them
                portraitCam.targetTexture = talkPortrait;
            }
            // Head and shoulders, from a little to one side.
            bool any = false;
            Bounds b = default;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            float top = any ? b.max.y : t.transform.position.y + 1.9f;
            Vector3 look = new Vector3(t.transform.position.x, top - 0.42f, t.transform.position.z);
            Vector3 dir = Quaternion.AngleAxis(22f, Vector3.up) * t.transform.forward;
            float away = 2.3f;
            // Someone crouched (Wendz in the brush): their head is lower than their bounds say, and there may be leaves in front.
            PersonBody person = t.GetComponentInChildren<PersonBody>();
            Transform head = person != null && person.Sitting && person.Human != null ? person.Human.Bone("Head") : null;
            if (head != null) { look = head.position - Vector3.up * 0.1f; away = 1.2f; }
            portraitCam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(13f * Mathf.Deg2Rad) * 2.3f / away) * Mathf.Rad2Deg;
            portraitCam.transform.position = look + dir * away + Vector3.up * 0.12f;
            portraitCam.transform.LookAt(look);
        }

        /// <summary>Each frame: the portrait camera films the person while the talk window is open (URP draws it into the texture).</summary>
        void TalkUpdate()
        {
            bool open = IsOpen(Window.Dialog) && dialogTalker != null && Icons.Face(dialogTalker) == null;
            if (open) TakePortrait();
            if (portraitCam != null && portraitCam.enabled != open) portraitCam.enabled = open;
        }

        void DrawDialog()
        {
            Rect r = Win(Window.Dialog, new Rect(SW / 2f - 430, SH - 560, 860, 400));
            Event e = Event.current;
            UI.Box(r, GUIContent.none);
            Talker t = Talker.Find(dialogTalker);

            // ---- Left: the talkPortrait in a gold frame, the name and what they do ----
            float pw = Mathf.Clamp(r.height - 110f, 120f, 230f);
            Rect frame = new Rect(r.x + 18, r.y + 30, pw, pw);
            Fill(frame, new Color(1f, 0.82f, 0.48f, 0.85f));
            Rect pic = new Rect(frame.x + 2, frame.y + 2, frame.width - 4, frame.height - 4);
            Fill(pic, new Color(0.16f, 0.13f, 0.11f, 1f));
            Texture face = dialogTalker == "note" ? Icons.Item("sealed_note") : Icons.Face(dialogTalker);   // the note has no face of its own
            if (e.type == EventType.Repaint)
            {
                if (face != null) UI.DrawTexture(pic, face, ScaleMode.ScaleAndCrop, false);
                else if (talkPortrait != null) UI.DrawTexture(pic, talkPortrait, ScaleMode.ScaleAndCrop, false);
            }
            var name = new GUIStyle(UI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = true };
            name.normal.textColor = HudGold;
            UI.Label(new Rect(frame.x - 10, frame.yMax + 8, frame.width + 20, 26), dialogSpeaker, name);
            string role = t != null && !string.IsNullOrEmpty(t.role) ? (t.role == "Waking" ? "Newly woken" : t.role) : (dialogTalker != null && dialogTalker.StartsWith("stone:") ? "Stone" : "");
            var sub = new GUIStyle(UI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperCenter };
            sub.normal.textColor = Muted;
            UI.Label(new Rect(frame.x - 10, frame.yMax + 32, frame.width + 20, 20), role, sub);

            // ---- Right: what they say, written out quickly; a click shows it all ----
            if (dialogRichOf != dialogText) { dialogRichOf = dialogText; dialogRich = Voice(dialogText ?? "", out dialogPlainLength); }
            int chars = Mathf.FloorToInt((Time.unscaledTime - dialogShownAt) * 140f);
            bool whole = chars >= dialogRich.Length;
            float optH = 34f, optGap = 5f;
            int n = dialogOptions.Count;
            float optsH = n * (optH + optGap);
            float x = frame.xMax + 22f, w = r.xMax - 20f - x;
            Rect textR = new Rect(x, r.y + 28, w, Mathf.Max(60f, r.height - 28 - optsH - 20f));
            var body = new GUIStyle(UI.skin.label) { fontSize = 17, richText = true, wordWrap = true, alignment = TextAnchor.UpperLeft };
            body.normal.textColor = BagSand;
            string shown = whole ? dialogRich : Reveal(dialogRich, chars);
            float need = UI.CalcHeight(body, dialogRich, textR.width - 18f);
            dialogScroll = UI.BeginScrollView(textR, dialogScroll, new Rect(0, 0, textR.width - 18f, Mathf.Max(need, textR.height - 2f)));
            UI.Label(new Rect(0, 0, textR.width - 18f, Mathf.Max(need, textR.height)), shown, body);
            UI.EndScrollView();
            if (!whole && e.type == EventType.MouseDown && textR.Contains(MouseP)) { dialogShownAt = -100f; e.Use(); }

            // ---- Replies: numbered rows; story replies in gold, the way out last ----
            float oy = r.yMax - 12f - optsH + optGap;
            for (int i = 0; i < n; i++)
            {
                var (id, label) = dialogOptions[i];
                Rect row = new Rect(x, oy + i * (optH + optGap), w, optH);
                bool hover = row.Contains(MouseP);
                bool story = id.StartsWith("q:") || id.StartsWith("start:");
                bool leave = id == "bye";
                bool asked = dialogAsked.Contains(id);
                if (e.type == EventType.Repaint)
                {
                    Fill(row, hover ? new Color(1f, 0.82f, 0.48f, asked ? 0.12f : 0.22f) : new Color(0.96f, 0.92f, 0.85f, asked ? 0.03f : 0.07f));
                    Fill(new Rect(row.x, row.y, 3, row.height), story ? HudGold : leave || asked ? new Color(Muted.r, Muted.g, Muted.b, asked ? 0.35f : Muted.a) : new Color(0.96f, 0.92f, 0.85f, 0.4f));
                    Rect key = new Rect(row.x + 10, row.y + 6, 22, 22);
                    Fill(key, new Color(0.96f, 0.92f, 0.85f, asked ? 0.4f : 0.9f));
                    var ks = new GUIStyle(UI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                    ks.normal.textColor = new Color(0.086f, 0.07f, 0.063f);
                    UI.Label(key, (i + 1).ToString(), ks);
                    var ls = new GUIStyle(UI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip, richText = true };
                    ls.normal.textColor = story ? HudGold : leave ? new Color(0.96f, 0.92f, 0.85f, 0.7f) : asked ? new Color(0.96f, 0.92f, 0.85f, 0.58f) : BagSand;
                    // Asked before: grayed and italic, with an "ASKED" tag at the right edge so it reads at a glance;
                    // picking it shows the answer again.
                    string shownLabel = asked ? $"<i>{label}</i>" : (story ? "<b>!</b>  " : "") + label;
                    UI.Label(new Rect(row.x + 42, row.y, row.width - (asked ? 110 : 48), row.height), shownLabel, ls);
                    if (asked)
                    {
                        var ts = new GUIStyle(UI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
                        ts.normal.textColor = new Color(0.78f, 0.72f, 0.62f, 0.8f);
                        UI.Label(new Rect(row.xMax - 96, row.y, 84, row.height), "ASKED", ts);
                    }
                }
                if (e.type == EventType.MouseDown && e.button == 0 && hover) { ChooseDialog(id); e.Use(); }
            }
        }
    }
}
