namespace Dfo.Server.Data.Chat;

/// <summary>Fields in the client's presentation snapshot that can match a carried item.</summary>
public readonly record struct ChatItemLinkKey(int ItemId, int AttributeSeed);

/// <summary>Public equipment attributes captured at the time a player posts a link.</summary>
public sealed record ChatItemDisplay(ChatItemLinkKey Key, string Name, byte Attribute, ushort Durability,
    bool Sealed, int EnchantCardId, byte EnchantUpgradeCount, byte AmplifyType, ushort AmplifyValue);
