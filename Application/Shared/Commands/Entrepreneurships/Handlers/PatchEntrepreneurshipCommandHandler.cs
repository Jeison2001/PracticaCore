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

            var hasInitiativeMetadata =
                request.Dto.InitiativeTitle != null ||
                request.Dto.EconomicSector != null ||
                request.Dto.MethodologicalAdvisorName != null ||
                request.Dto.IdMethodologicalAdvisor.HasValue;

            if (hasInitiativeMetadata)
            {
                var currentState = await _unitOfWork.GetRepository<StateStage, int>()
                    .GetByIdAsync(entity.IdStateStage);
                if (currentState == null ||
                    currentState.IsFinalStateForStage ||
                    currentState.IsFinalStateForModalityOverall ||
                    currentState.IsRejectionState)
                {
                    throw new InvalidOperationException(
                        "No es posible modificar los metadatos de la iniciativa en una fase cerrada o rechazada.");
                }

                if (request.Dto.InitiativeTitle != null)
                {
                    var value = request.Dto.InitiativeTitle.Trim();
                    if (value.Length > 500)
                        throw new InvalidOperationException("El título de la iniciativa no puede exceder 500 caracteres.");
                    entity.InitiativeTitle = value;
                    updatedProperties.Add(x => x.InitiativeTitle);
                }

                if (request.Dto.EconomicSector != null)
                {
                    var value = request.Dto.EconomicSector.Trim();
                    if (value.Length > 200)
                        throw new InvalidOperationException("El sector económico no puede exceder 200 caracteres.");
                    entity.EconomicSector = value;
                    updatedProperties.Add(x => x.EconomicSector);
                }

                if (request.Dto.IdMethodologicalAdvisor.HasValue)
                {
                    var advisorId = request.Dto.IdMethodologicalAdvisor.Value;
                    if (advisorId <= 0)
                    {
                        // 0 = limpiar: sin asesor metodológico asociado.
                        entity.IdMethodologicalAdvisor = null;
                        entity.MethodologicalAdvisorName = null;
                    }
                    else
                    {
                        var advisor = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(advisorId);
                        if (advisor == null || !advisor.StatusRegister)
                            throw new InvalidOperationException("El asesor metodológico indicado no existe o está inactivo.");

                        var cargoHabilitado = await _unitOfWork.GetRepository<TeacherEnabledCargo, int>()
                            .AnyAsync(x => x.IdUser == advisorId &&
                                           x.TypeTeachingAssignment.Code == "ASESOR" &&
                                           x.StatusRegister,
                                      cancellationToken);
                        if (!cargoHabilitado)
                            throw new InvalidOperationException("El docente no tiene habilitado el cargo de Asesor (ASESOR) para actuar como asesor metodológico.");

                        entity.IdMethodologicalAdvisor = advisorId;
                        entity.MethodologicalAdvisorName = string.Join(" ", advisor.FirstName, advisor.LastName).Trim();
                    }
                    updatedProperties.Add(x => x.IdMethodologicalAdvisor);
                    updatedProperties.Add(x => x.MethodologicalAdvisorName);
                }
                else if (request.Dto.MethodologicalAdvisorName != null)
                {
                    // Ruta legada de texto libre (o vacío para limpiar): sin ID asociado.
                    var value = request.Dto.MethodologicalAdvisorName.Trim();
                    if (value.Length > 250)
                        throw new InvalidOperationException("El nombre del asesor metodológico no puede exceder 250 caracteres.");
                    entity.MethodologicalAdvisorName = value;
                    entity.IdMethodologicalAdvisor = null;
                    updatedProperties.Add(x => x.MethodologicalAdvisorName);
                    updatedProperties.Add(x => x.IdMethodologicalAdvisor);
                }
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
