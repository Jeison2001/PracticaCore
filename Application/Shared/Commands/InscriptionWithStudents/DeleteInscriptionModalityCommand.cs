using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.InscriptionWithStudents
{
    public record DeleteInscriptionModalityCommand(
        int InscriptionModalityId,
        string Reason,
        CurrentUserInfo CurrentUser) : IRequest<DeleteInscriptionModalityResponseDto>;
}
