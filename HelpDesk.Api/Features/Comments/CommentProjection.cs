using HelpDesk.Api.Features.Tickets;
using JasperFx.Events;
using Marten.Events.Projections;

namespace HelpDesk.Api.Features.Comments;

// Документ комментария строится из события CommentAdded в той же транзакции (встроенная проекция).
// Источник правды один, событие; документ нужен для выборок и постраничной загрузки, его можно пересобрать из событий
public partial class CommentProjection : EventProjection
{
    public TicketComment Transform(IEvent<CommentAdded> e) => new(
        e.Data.CommentId, e.StreamId, e.Data.AuthorId, e.Data.AuthorName,
        e.Data.Text, e.Data.Internal, e.Timestamp);
}
