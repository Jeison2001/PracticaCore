using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.InscriptionWithStudents
{
    public record RemoveStudentFromInscriptionCommand(
        int InscriptionModalityId,
        int UserId,
        CurrentUserInfo? CurrentUser) : IRequest<InscriptionWithStudentsResponseDto>;
}
