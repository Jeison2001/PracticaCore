using Application.Shared.DTOs.Evaluations;
using Domain.Common.Users;
using MediatR;

namespace Application.Features.Evaluations.Commands
{
    /// <summary>
    /// Registra una observación de acompañamiento docente (DIRECTOR, CO_DIRECTOR o ASESOR)
    /// sobre Proposal, PreliminaryProject, ProjectFinal o Entrepreneurship.
    /// Inserta en Evaluation con EvaluationType OBSERVACION_ACOMPANAMIENTO y
    /// Result = SEGUIMIENTO_{CARGO}, sin modificar IdStateStage.
    /// </summary>
    public record CreateEvaluationObservationCommand(
        CreateEvaluationObservationDto Dto,
        CurrentUserInfo CurrentUser
    ) : IRequest<ObservationHistoryItemDto>;
}
