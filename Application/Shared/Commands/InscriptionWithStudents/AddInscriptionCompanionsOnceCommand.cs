using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.InscriptionWithStudents
{
    public record AddInscriptionCompanionsOnceCommand(
        int InscriptionModalityId,
        AddInscriptionCompanionsDto Dto,
        CurrentUserInfo? CurrentUser) : IRequest<InscriptionWithStudentsResponseDto>;
}
