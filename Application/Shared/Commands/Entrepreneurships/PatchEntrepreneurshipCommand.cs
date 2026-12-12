using Application.Shared.DTOs.Entrepreneurships;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.Entrepreneurships
{
    public record PatchEntrepreneurshipCommand(
        int Id,
        EntrepreneurshipPatchDto Dto,
        CurrentUserInfo CurrentUser
    ) : IRequest<EntrepreneurshipDto>;
}
