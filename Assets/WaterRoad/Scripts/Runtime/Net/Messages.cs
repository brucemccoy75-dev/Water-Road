using FishNet.Broadcast;

namespace WaterRoad.Net
{
    // Client -> server
    public struct LoginRequest : IBroadcast
    {
        public string Username;
        public string Password;
        public bool CreateAccount;
    }

    public struct CreateCharacterRequest : IBroadcast
    {
        public string Name;
        public string Era;
        public string Expertise;
        /// <summary>HumanLook.Encode(); empty = the default for the name.</summary>
        public string Look;
    }

    public struct PlayRequest : IBroadcast
    {
        public long CharacterId;
    }

    // Server -> client
    public struct CharacterSummary
    {
        public long Id;
        public string Name;
        public string Era;
        public string Expertise;
        public int Level;
        public string Look;
    }

    /// <summary>Answer to a login or a character change: ok + the account's characters, or an error.</summary>
    public struct AccountState : IBroadcast
    {
        public bool Ok;
        public string Message;
        public string Username;
        public CharacterSummary[] Characters;
    }

    public enum ChatKind : byte { Say, System, Combat, Loot, Xp, Slip, Story }

    /// <summary>A line for the chat box: player speech, system notes, combat and loot lines.</summary>
    public struct ChatMessage : IBroadcast
    {
        public ChatKind Kind;
        public string From;
        public string Text;
    }
}
