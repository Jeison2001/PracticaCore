using Application.Shared.DTOs.Users;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Commands.Users
{
    public record DeleteUserPermanentlyCommand(int UserId, CurrentUserInfo? CurrentUser)
        : IRequest<DeleteUserPermanentlyResponseDto>;
}
