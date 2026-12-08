namespace HelpDesk.Api.Features.Tenants;

public record Invitation(Guid Id, Guid TenantId, string Role, string CreatedBy, DateTimeOffset ExpiresAt, string? UsedBy);

public record InvitationUse(Guid Id, string UserId);
