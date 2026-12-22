using System;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Server;

namespace WaterRoad
{
    /// <summary>
    /// The player's line to the server: intents go up as ServerRpcs (interact, sit, chat, attack,
    /// use a hotbar slot...), and the server's answers come back as TargetRpcs. Every rule is
    /// decided in GameServer; this class only carries messages.
    /// </summary>
    public sealed class PlayerActions : NetworkBehaviour
    {
        public static PlayerActions Local { get; private set; }

        /// <summary>Client events the HUD listens to.</summary>
        public static event Action<string> Toast;
        public static event Action<string, bool> LootPop;         // floating words over you: an item or coin you got (white), or experience (gold, xp true)
        public static event Action<string, string> Died;
        public static event Action<string, string> Flash;         // a flash without dying (the finale)          // flash title, flash text (empty if no flash)
        public static event Action<string, string> Dialog;        // speaker, text with options
        public static event Action<byte[]> StateArrived;          // serialized PlayerView (inventory, quests...)
        public static event Action<string, float> Cooldown;
        public static event Action<string, float> Readying;

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner) Local = this;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (Local == this) Local = null;
        }

        static GameServer Server => GameServer.Instance;

        // ---- Client -> server ----

        [ServerRpc] public void CmdInteract(string id) => Server?.Interact(this, id);
        [ServerRpc] public void CmdSit(bool sit) => Server?.Sit(this, sit);
        [ServerRpc] public void CmdChat(string text) => Server?.Chat(this, text);
        [ServerRpc] public void CmdLanded(float fallSpeed) => Server?.Landed(this, fallSpeed);
        [ServerRpc] public void CmdDrowning(bool on) => Server?.SetDrowning(this, on);
        [ServerRpc] public void CmdStuck(float seconds) => Server?.ReportStuck(this, seconds);
        [ServerRpc] public void CmdTarget(NetworkObject target) => Server?.SetTarget(this, target);
        [ServerRpc] public void CmdAutoAttack(bool on) => Server?.AutoAttack(this, on);
        [ServerRpc] public void CmdUseSlot(int slot) => Server?.UseSlot(this, slot);
        [ServerRpc] public void CmdUseAbility(string abilityId) => Server?.UseAbility(this, abilityId);
        [ServerRpc] public void CmdSpendStat(int stat) => Server?.SpendStat(this, stat);
        [ServerRpc] public void CmdTrain(string expertise) => Server?.Train(this, expertise);
        [ServerRpc] public void CmdSetHotbar(int slot, string entry) => Server?.SetHotbar(this, slot, entry);
        [ServerRpc] public void CmdItem(string verb, string slot, string arg) => Server?.ItemAction(this, verb, slot, arg);
        [ServerRpc] public void CmdCraft(string recipeId) => Server?.Craft(this, recipeId);
        [ServerRpc] public void CmdDialog(string talker, string option) => Server?.DialogChoice(this, talker, option);
        [ServerRpc] public void CmdIntroDone() => Server?.IntroDone(this);
        [ServerRpc] public void CmdCutsceneDone(string id, bool played, bool skipped) => Server?.CutsceneDone(this, id, played, skipped);
        [ServerRpc] public void CmdRequestState() => Server?.SendState(this);

        // ---- Server -> client ----

        [TargetRpc]
        public void TargetTeleport(NetworkConnection conn, Vector3 pos, float yaw)
        {
            GetComponent<PlayerMotor>().Teleport(pos, yaw);
        }

        /// <summary>Every client: this player's body plays an action (cast, castall, shoot, swing, gather).</summary>
        [ObserversRpc]
        public void RpcAct(string what)
        {
            PersonBody pb = GetComponent<PlayerCharacter>()?.Person;
            if (pb != null) pb.Act(what);
        }

        /// <summary>Every client that sees this player: play a phase of an ability's effect (World/Fx/SpellFx).
        /// target may be null; seconds is the readying time for Begin.</summary>
        [ObserversRpc]
        public void RpcFx(string ability, byte phase, NetworkObject target, float seconds)
        {
            if (NetworkBootstrap.IsHeadless) return;
            WaterRoad.World.SpellFx.Received++;
            WaterRoad.World.SpellFx.Play(ability, (WaterRoad.World.FxPhase)phase, transform, target != null ? target.transform : null, seconds);
        }

        /// <summary>You came into the world: the sky starts dark and races up to the morning (DayNight, 12-20).</summary>
        /// <summary>Play a cutscene here, then tell the server it is over (GameServer.Scenes.cs).</summary>
        [TargetRpc]
        public void TargetCutscene(NetworkConnection conn, string id)
        {
            GetComponent<PlayerMotor>().BotGoal = null;
            if (!Cutscenes.Cutscene.Play(id, skipped => { if (this != null && IsClientInitialized) CmdCutsceneDone(id, true, skipped); }))
                CmdCutsceneDone(id, false, false);
        }

        [TargetRpc] public void TargetSunrise(NetworkConnection conn) => WaterRoad.World.DayNight.BeginSunrise();
        [TargetRpc] public void TargetToast(NetworkConnection conn, string text) => Toast?.Invoke(text);
        /// <summary>A toast from client code (the tutorial's bounds, PlayerMotor).</summary>
        public static void LocalToast(string text) => Toast?.Invoke(text);
        /// <summary>Loot (white) or experience (gold) floating over your head, like the combat numbers but in words (Hud.Floats).</summary>
        [TargetRpc] public void TargetLootPop(NetworkConnection conn, string text, bool xp) => LootPop?.Invoke(text, xp);
        [TargetRpc] public void TargetDied(NetworkConnection conn, string flashTitle, string flashText) => Died?.Invoke(flashTitle, flashText);
        [TargetRpc] public void TargetFlash(NetworkConnection conn, string title, string text) => Flash?.Invoke(title, text);
        [TargetRpc] public void TargetDialog(NetworkConnection conn, string speaker, string text) => Dialog?.Invoke(speaker, text);
        [TargetRpc] public void TargetState(NetworkConnection conn, byte[] view) { WaterRoad.Data.PlayerView.Receive(view); StateArrived?.Invoke(view); }
        /// <summary>An ability (or the global cooldown, id "") went on cooldown for this many seconds.</summary>
        [TargetRpc] public void TargetCooldown(NetworkConnection conn, string id, float seconds) => Cooldown?.Invoke(id, seconds);
        /// <summary>Readying bar: name and seconds; 0 seconds clears it (fired or interrupted).</summary>
        [TargetRpc] public void TargetReadying(NetworkConnection conn, string name, float seconds) => Readying?.Invoke(name, seconds);
    }
}
