using Application.Features.Shared.Services;
using Application.Shared.DTOs.Users;
using Domain.Interfaces.Repositories;
using MediatR;

namespace Application.Shared.Queries.Users.Handlers
{
    public class GetUserDeletionEligibilityQueryHandler
        : IRequestHandler<GetUserDeletionEligibilityQuery, UserDeletionEligibilityDto>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetUserDeletionEligibilityQueryHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<UserDeletionEligibilityDto> Handle(
            GetUserDeletionEligibilityQuery request,
            CancellationToken cancellationToken)
        {
            var evaluation = await UserDeletionGuardService.EvaluateAsync(
                _unitOfWork,
                request.UserId,
                request.CurrentUser?.UserId,
                cancellationToken);

            return evaluation.Eligibility;
        }
    }
}
