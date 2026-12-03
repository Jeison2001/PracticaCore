using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Queries.InscriptionWithStudents
{
    public record GetInscriptionWithStudentsQuery(int Id, CurrentUserInfo? CurrentUser = null) : IRequest<InscriptionWithStudentsResponseDto>;
}
