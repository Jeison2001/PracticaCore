using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.InscriptionWithStudents
{
    public record AddStudentToInscriptionCommand(
        int InscriptionModalityId,
        AddStudentToInscriptionDto Dto,
        CurrentUserInfo? CurrentUser) : IRequest<InscriptionWithStudentsResponseDto>;
}
