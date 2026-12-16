using Application.Shared.DTOs.Users;
using Domain.Common.Users;
using MediatR;

namespace Application.Shared.Queries.Users
{
    public record GetUserDeletionEligibilityQuery(int UserId, CurrentUserInfo? CurrentUser)
        : IRequest<UserDeletionEligibilityDto>;
}
