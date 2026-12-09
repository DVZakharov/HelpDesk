namespace HelpDesk.Api.Features.Tickets;

// От имени «системы» выполняются действия, которые не делал ни один пользователь (например, автозакрытие)
public static class SystemActor
{
    public const string Id = "system";
    public const string Name = "Система";
}
