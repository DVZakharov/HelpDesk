namespace HelpDesk.Api.Features.Tenants;

// Приглашение глобальное: принимается до появления членства
public record Invitation(Guid Id, Guid TenantId, string Role, string CreatedBy, DateTimeOffset ExpiresAt, string? UsedBy);

// Отметка «приглашение принято»: Id равен коду приглашения, вставка уникальна, поэтому принять его могут не двое сразу
public record InvitationUse(Guid Id, string UserId);
