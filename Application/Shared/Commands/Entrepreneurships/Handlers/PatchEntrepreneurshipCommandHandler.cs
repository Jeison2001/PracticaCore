using Application.Common.Services;
using Application.Common.Services.Jobs;
using Domain.Interfaces.Services.Jobs;
using Application.Shared.DTOs.Entrepreneurships;
using AutoMapper;
using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;

namespace Application.Shared.Commands.Entrepreneurships.Handlers
{
    public class PatchEntrepreneurshipCommandHandler : IRequestHandler<PatchEntrepreneurshipCommand, EntrepreneurshipDto>
    {
        private readonly IRepository<Entrepreneurship, int> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly IJobEnqueuer _jobEnqueuer;
        private readonly ILogger<PatchEntrepreneurshipCommandHandler> _logger;

        public PatchEntrepreneurshipCommandHandler(
            IRepository<Entrepreneurship, int> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper,
            IJobEnqueuer jobEnqueuer,
            ILogger<PatchEntrepreneurshipCommandHandler> logger)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _jobEnqueuer = jobEnqueuer;
            _logger = logger;
        }

        public async Task<EntrepreneurshipDto> Handle(PatchEntrepreneurshipCommand request, CancellationToken cancellationToken)
        {
            var entity = await _repository.GetByIdAsync(request.Id);
            if (entity == null)
                throw new KeyNotFoundException($"Entrepreneurship with ID {request.Id} not found.");

            var originalStateId = entity.IdStateStage;
            var originalObservations = entity.Observations;

            await MinorModalityAuthorizationHelper.EnsureAuthorizedForPatchAsync(
                _unitOfWork,
                entity.Id,
                request.Dto.IdStateStage,
                request.CurrentUser,
                [PermissionCodes.Emprendimiento.N3EMSGR],
                cancellationToken);

            _logger.LogInformation("Patching Entrepreneurship Id={Id}. StateStage={State}, Observations={Obs}",
                request.Id, request.Dto.IdStateStage, request.Dto.Observations);

            var updatedProperties = new List<Expression<Func<Entrepreneurship, object?>>>();

            entity.IdUserUpdatedAt = request.CurrentUser.UserId;
            entity.UpdatedAt = DateTimeOffset.UtcNow;
            updatedProperties.Add(x => x.IdUserUpdatedAt);
            updatedProperties.Add(x => x.UpdatedAt);

            if (request.Dto.IdStateStage.HasValue)
            {
                await ModalityStateHelper.ValidateStateTransitionAndCheckRejectionAsync(
                    _unitOfWork,
                    entity.Id,
                    originalStateId,
                    request.Dto.IdStateStage.Value,
                    allowCrossStageWithinSameModality: false,
                    cancellationToken);

                entity.IdStateStage = request.Dto.IdStateStage.Value;
                updatedProperties.Add(x => x.IdStateStage);
            }

            if (request.Dto.Observations != null)
            {
                entity.Observations = request.Dto.Observations;
                updatedProperties.Add(x => x.Observations);
            }

            await ObservationHistoryHelper.CreateIfChangedAsync(
                _unitOfWork,
                entityType: nameof(Entrepreneurship),
                entityId: entity.Id,
                evaluatorId: request.CurrentUser.UserId ?? 0,
                evaluationTypeCode: EvaluationTypeCodes.Entrepreneurship,
                newObservations: request.Dto.Observations,
                previousObservations: originalObservations,
                cancellationToken: cancellationToken,
                effectiveStateStageId: entity.IdStateStage);

            await _repository.UpdatePartialAsync(entity, updatedProperties.ToArray());
            await _unitOfWork.CommitAsync(cancellationToken);

            if (request.Dto.IdStateStage.HasValue && request.Dto.IdStateStage.Value != originalStateId)
                _jobEnqueuer.Enqueue<INotificationBackgroundJob>(x => x.HandleEntrepreneurshipChangeAsync(request.Id, originalStateId));

            return _mapper.Map<EntrepreneurshipDto>(entity);
        }
    }
}
