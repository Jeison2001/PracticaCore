using Application.Shared.Commands.InscriptionModalities;
using Application.Shared.DTOs.InscriptionModalities;
using AutoMapper;
using Domain.Constants;
using Domain.Entities;
using Application.Common.Services;
using Application.Common.Services.Jobs;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services.Jobs;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;

namespace Application.Shared.Commands.InscriptionModalities.Handlers
{
    /// <summary>
    /// Actualización parcial de InscriptionModality: estado, observaciones y fecha de aprobación.
    /// Las observaciones son requeridas al rechazar. ApprovalDate se establece automáticamente
    /// al transicionar al estado APROBADO. Encola HandleInscriptionChangeAsync al cambiar estado,
    /// que dispara notificaciones INSCRIPTION_APPROVED o INSCRIPTION_REJECTED.
    /// </summary>
    public class PatchInscriptionModalityCommandHandler : IRequestHandler<PatchInscriptionModalityCommand, InscriptionModalityDto>
    {
        private readonly IRepository<InscriptionModality, int> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly IJobEnqueuer _jobEnqueuer;
        private readonly ILogger<PatchInscriptionModalityCommandHandler> _logger;

        public PatchInscriptionModalityCommandHandler(
            IRepository<InscriptionModality, int> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper,
            IJobEnqueuer jobEnqueuer,
            ILogger<PatchInscriptionModalityCommandHandler> logger)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _jobEnqueuer = jobEnqueuer;
            _logger = logger;
        }

        public async Task<InscriptionModalityDto> Handle(PatchInscriptionModalityCommand request, CancellationToken cancellationToken)
        {
            var entity = await _repository.GetByIdAsync(request.Id);
            if (entity == null)
                throw new KeyNotFoundException($"InscriptionModality with ID {request.Id} not found.");

            if (!entity.StatusRegister)
                throw new InvalidOperationException("No se puede modificar una inscripción que ya fue eliminada/inactivada.");

            var originalStateId = entity.IdStateInscription;
            var originalObservations = entity.Observations;

            _logger.LogInformation(
                "Patching InscriptionModality Id={Id}. Changes: StateInscription={State}, Observations={Obs}, ApprovalDate={Date}",
                request.Id,
                request.Dto.IdStateInscription,
                request.Dto.Observations,
                request.Dto.ApprovalDate);

            var updatedProperties = new List<Expression<Func<InscriptionModality, object?>>>();

            // Always update tracking fields FIRST (before state change to ensure domain event captures correct user)
            entity.IdUserUpdatedAt = request.CurrentUser.UserId;
            entity.UpdatedAt = DateTimeOffset.UtcNow;
            updatedProperties.Add(x => x.IdUserUpdatedAt);
            updatedProperties.Add(x => x.UpdatedAt);

            bool isApprovalTransition = false;
            if (request.Dto.IdStateInscription.HasValue)
            {
                var stateRepo = _unitOfWork.GetRepository<Domain.Entities.StateInscription, int>();
                var currentState = await stateRepo.GetByIdAsync(originalStateId);
                if (currentState != null && currentState.IsFinalStateForStage)
                {
                    throw new InvalidOperationException($"No se puede modificar el estado de una inscripción que ya se encuentra en estado '{currentState.Name}'.");
                }

                var newState = await stateRepo.GetByIdAsync(request.Dto.IdStateInscription.Value);
                isApprovalTransition = newState?.Code == Domain.Constants.StateInscriptionCodes.Aprobado;

                if (isApprovalTransition)
                {
                    var activeStudents = (await _unitOfWork.GetRepository<UserInscriptionModality, int>()
                        .GetAllAsync(x => x.IdInscriptionModality == entity.Id && x.StatusRegister)).ToList();

                    if (!activeStudents.Any(x => x.IsConfirmed))
                        throw new InvalidOperationException("La inscripción no tiene estudiantes confirmados activos.");

                    if (activeStudents.Any(x => !x.IsConfirmed))
                        throw new InvalidOperationException("No se puede aprobar la inscripción mientras existan co-estudiantes pendientes de confirmar su participación.");
                }

                entity.IdStateInscription = request.Dto.IdStateInscription.Value;
                updatedProperties.Add(x => x.IdStateInscription);

                if (newState != null && newState.IsRejectionState)
                {
                    entity.IsFinalRejection = true;
                    updatedProperties.Add(x => x.IsFinalRejection);
                }
            }

            if (isApprovalTransition)
            {
                entity.ApprovalDate = DateTimeOffset.UtcNow;
                updatedProperties.Add(x => x.ApprovalDate);
            }
            else if (entity.ApprovalDate.HasValue)
            {
                entity.ApprovalDate = null;
                updatedProperties.Add(x => x.ApprovalDate);
            }

            // Validar que si NO es aprobación, las observaciones son requeridas
            if (!isApprovalTransition && string.IsNullOrWhiteSpace(request.Dto.Observations))
            {
                throw new ValidationException("Las observaciones son requeridas cuando se rechaza un registro de trabajo de grado.");
            }

            if (request.Dto.Observations != null)
            {
                entity.Observations = request.Dto.Observations;
                updatedProperties.Add(x => x.Observations);
            }

            string? inscriptionStateCode = null;
            if (entity.IdStateInscription > 0)
            {
                var stateInscriptionRepo = _unitOfWork.GetRepository<Domain.Entities.StateInscription, int>();
                var effectiveState = stateInscriptionRepo != null
                    ? await stateInscriptionRepo.GetByIdAsync(entity.IdStateInscription)
                    : null;
                inscriptionStateCode = effectiveState?.Code;
                if (string.Equals(inscriptionStateCode, StateInscriptionCodes.Pendiente, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(request.Dto.Observations))
                {
                    inscriptionStateCode = "PENDIENTE_OBSERVACIONES";
                }
            }

            // Registrar historial de observaciones solo si hay texto nuevo/distinto
            await ObservationHistoryHelper.CreateIfChangedAsync(_unitOfWork,
                entityType: nameof(InscriptionModality),
                entityId: entity.Id,
                evaluatorId: request.CurrentUser.UserId ?? 0,
                evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                newObservations: request.Dto.Observations,
                previousObservations: originalObservations,
                cancellationToken: cancellationToken,
                result: inscriptionStateCode);

            await _repository.UpdatePartialAsync(entity, updatedProperties.ToArray());
            await _unitOfWork.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "InscriptionModality Id={Id} patched successfully. New state: {State}",
                request.Id, entity.IdStateInscription);

            // Trigger notification if state changed (matches logic in UpdateInscriptionWithStudentsHandler)
            if (request.Dto.IdStateInscription.HasValue && request.Dto.IdStateInscription.Value != originalStateId)
            {
                _logger.LogInformation(
                    "Inscription state changed from {OldState} to {NewState}. Enqueuing notification job.",
                    originalStateId, entity.IdStateInscription);
                
                _jobEnqueuer.Enqueue<INotificationBackgroundJob>(x => 
                    x.HandleInscriptionChangeAsync(request.Id, originalStateId));
            }

            return _mapper.Map<InscriptionModalityDto>(entity);
        }
    }
}

