using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Pvp;

public sealed record StreetAssaultInvitation(SelectedSessionIdentity Inviter, SelectedSessionIdentity Invitee);

public interface IStreetAssaultInvitationDomainService
{
    const string ProbeSetting = "StreetAssault:InvitationProbeEnabled";

    bool Enabled { get; }
    ValueTask<bool> InviteAsync(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee, CancellationToken ct);
    StreetAssaultInvitation? FindResponse(SelectedSessionIdentity invitee, ushort inviterWireUserId);

    /// <summary>The pending invitation this exact session sent or is answering, or null.</summary>
    StreetAssaultInvitation? Find(SelectedSessionIdentity session);
    ValueTask<bool> CanAcceptAsync(StreetAssaultInvitation invitation, CancellationToken ct);
    void Close(StreetAssaultInvitation invitation);
    IReadOnlyList<StreetAssaultInvitation> RemoveInvalid();
}
