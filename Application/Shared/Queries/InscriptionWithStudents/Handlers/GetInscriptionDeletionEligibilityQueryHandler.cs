using Application.Features.Shared.Services;
using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Interfaces.Repositories;
using MediatR;

namespace Application.Shared.Queries.InscriptionWithStudents.Handlers
{
    public class GetInscriptionDeletionEligibilityQueryHandler
        : IRequestHandler<GetInscriptionDeletionEligibilityQuery, InscriptionDeletionEligibilityDto>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetInscriptionDeletionEligibilityQueryHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<InscriptionDeletionEligibilityDto> Handle(
            GetInscriptionDeletionEligibilityQuery request,
            CancellationToken cancellationToken)
        {
            var evaluation = await InscriptionDeletionGuardService.EvaluateAsync(
                _unitOfWork,
                request.InscriptionModalityId,
                cancellationToken);

            return evaluation.Eligibility;
        }
    }
}
