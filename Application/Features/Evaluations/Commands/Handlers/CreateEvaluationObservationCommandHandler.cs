using Application.Common.Services;
using Application.Common.Services.Jobs;
using Application.Shared.DTOs.Evaluations;
using Domain.Common.Users;
using Domain.Constants;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services.Jobs;
using MediatR;

namespace Application.Features.Evaluations.Commands.Handlers
{
    /// <summary>
    /// Registra una observación de acompañamiento docente en la tabla transversal Evaluation.
    /// Requisitos: asignación docente activa y confirmada con cargo DIRECTOR, CO_DIRECTOR o
    /// ASESOR en la inscripción, y fase abierta (sin estado final ni de rechazo).
    /// Nunca modifica IdStateStage: el dictamen oficial del Comité/Jurados queda intacto.
    /// </summary>
    public class CreateEvaluationObservationCommandHandler
        : IRequestHandler<CreateEvaluationObservationCommand, ObservationHistoryItemDto>
    {
        private static readonly HashSet<string> SupportedEntityTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            nameof(Proposal),
            nameof(PreliminaryProject),
            nameof(ProjectFinal),
            nameof(Entrepreneurship)
        };

        private static readonly HashSet<string> AllowedCargos = new(StringComparer.OrdinalIgnoreCase)
        {
            "DIRECTOR",
            "CO_DIRECTOR",
            "ASESOR"
        };

        private readonly IUnitOfWork _unitOfWork;
        private readonly IJobEnqueuer _jobEnqueuer;

        public CreateEvaluationObservationCommandHandler(IUnitOfWork unitOfWork, IJobEnqueuer jobEnqueuer)
        {
            _unitOfWork = unitOfWork;
            _jobEnqueuer = jobEnqueuer;
        }

        public async Task<ObservationHistoryItemDto> Handle(
            CreateEvaluationObservationCommand request,
            CancellationToken cancellationToken)
        {
            var currentUserId = request.CurrentUser?.UserId;
            if (!currentUserId.HasValue || currentUserId.Value <= 0)
                throw new UnauthorizedAccessException("Usuario no autenticado.");

            var entityType = request.Dto.EntityType?.Trim() ?? string.Empty;
            if (!SupportedEntityTypes.Contains(entityType))
                throw new InvalidOperationException($"El tipo de entidad '{entityType}' no soporta observaciones de acompañamiento.");

            if (request.Dto.EntityId <= 0)
                throw new InvalidOperationException("El identificador de la entidad no es válido.");

            var trimmed = request.Dto.Observations?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                throw new InvalidOperationException("La observación no puede estar vacía.");

            // Las cuatro entidades comparten clave 1:1 con InscriptionModality
            var inscriptionId = request.Dto.EntityId;
            var inscription = await _unitOfWork.GetRepository<InscriptionModality, int>().GetByIdAsync(inscriptionId)
                ?? throw new KeyNotFoundException($"InscriptionModality with ID {inscriptionId} not found.");

            if (!inscription.StatusRegister)
                throw new InvalidOperationException("No se puede registrar la observación porque la inscripción fue eliminada/inactivada.");

            // 1. Asignación docente activa y confirmada con cargo permitido
            var cargoCode = await GetConfirmedTeacherCargoAsync(inscriptionId, currentUserId.Value, cancellationToken)
                ?? throw new ForbiddenAccessException(
                    "No tiene una asignación docente activa y confirmada (DIRECTOR, CO_DIRECTOR o ASESOR) en esta inscripción.");

            // 2. Fase abierta (sin estado final de etapa, final global ni rechazo)
            await EnsurePhaseOpenAsync(entityType, request.Dto.EntityId, cancellationToken);

            // 3. Tipo de evaluación de acompañamiento
            var typeRepo = _unitOfWork.GetRepository<EvaluationType, int>();
            var evalType = await typeRepo.GetFirstOrDefaultAsync(
                t => t.Code == EvaluationTypeCodes.AccompanimentObservation && t.StatusRegister, cancellationToken)
                ?? throw new InvalidOperationException(
                    $"No se encontró el tipo de evaluación '{EvaluationTypeCodes.AccompanimentObservation}'.");

            // 4. Insertar la observación SIN modificar IdStateStage
            var evaluation = new Evaluation
            {
                EntityType = entityType,
                EntityId = request.Dto.EntityId,
                IdEvaluationType = evalType.Id,
                IdEvaluator = currentUserId.Value,
                Result = $"SEGUIMIENTO_{cargoCode.ToUpperInvariant()}",
                Observations = trimmed,
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow,
                IdUserCreatedAt = currentUserId.Value,
                OperationRegister = "OBSERVACION_ACOMPANAMIENTO"
            };
            await _unitOfWork.GetRepository<Evaluation, int>().AddAsync(evaluation);
            await _unitOfWork.CommitAsync(cancellationToken);

            // 5. Notificar a los estudiantes confirmados de la inscripción
            _jobEnqueuer.Enqueue<INotificationBackgroundJob>(
                x => x.HandleAdvisorObservationAddedAsync(evaluation.Id));

            // El frontend antepone esta respuesta al historial: incluir nombre y cargo
            // del evaluador para que el badge de acompañamiento se pinte de inmediato.
            var evaluator = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(evaluation.IdEvaluator);
            var cargoType = await _unitOfWork.GetRepository<TypeTeachingAssignment, int>().GetFirstOrDefaultAsync(
                t => t.Code == cargoCode, cancellationToken);

            return new ObservationHistoryItemDto
            {
                Id = evaluation.Id,
                EntityId = evaluation.EntityId,
                IdEvaluator = evaluation.IdEvaluator,
                EvaluatorName = evaluator is null
                    ? null
                    : string.Join(" ", new[] { evaluator.FirstName, evaluator.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))),
                IdEvaluationType = evaluation.IdEvaluationType,
                EvaluationTypeCode = evalType.Code,
                EvaluationTypeName = evalType.Name,
                Result = evaluation.Result,
                Observations = evaluation.Observations,
                CreatedAt = evaluation.CreatedAt,
                UpdatedAt = evaluation.UpdatedAt,
                EvaluatorCargoCode = cargoCode,
                EvaluatorCargoName = cargoType?.Name,
                IsAccompanimentObservation = true
            };
        }

        /// <summary>Devuelve el cargo docente confirmado (DIRECTOR/CO_DIRECTOR/ASESOR) o null.</summary>
        private async Task<string?> GetConfirmedTeacherCargoAsync(
            int inscriptionId, int userId, CancellationToken cancellationToken)
        {
            var taRepo = _unitOfWork.GetRepository<TeachingAssignment, int>();
            var assignments = (await taRepo.GetAllAsync(
                x => x.IdInscriptionModality == inscriptionId &&
                     x.IdTeacher == userId &&
                     x.StatusRegister &&
                     x.RevocationDate == null &&
                     x.IsConfirmed)).ToList();

            if (assignments.Count == 0)
                return null;

            var typeIds = assignments.Select(a => a.IdTypeTeachingAssignment).Distinct().ToList();
            var typeRepo = _unitOfWork.GetRepository<TypeTeachingAssignment, int>();
            var types = (await typeRepo.GetAllAsync(t => typeIds.Contains(t.Id)))
                .ToDictionary(t => t.Id, t => t.Code);

            foreach (var cargo in new[] { "DIRECTOR", "CO_DIRECTOR", "ASESOR" })
            {
                if (assignments.Any(a => types.TryGetValue(a.IdTypeTeachingAssignment, out var code)
                                       && string.Equals(code, cargo, StringComparison.OrdinalIgnoreCase)))
                    return cargo;
            }

            return null;
        }

        /// <summary>Valida que la fase de la entidad esté abierta (no final ni rechazada).</summary>
        private async Task EnsurePhaseOpenAsync(string entityType, int entityId, CancellationToken cancellationToken)
        {
            int stateStageId = entityType switch
            {
                nameof(Proposal) => (await _unitOfWork.GetRepository<Proposal, int>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(PreliminaryProject) => (await _unitOfWork.GetRepository<PreliminaryProject, int>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(ProjectFinal) => (await _unitOfWork.GetRepository<ProjectFinal, int>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(Entrepreneurship) => (await _unitOfWork.GetRepository<Entrepreneurship, int>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                _ => 0
            };

            if (stateStageId <= 0)
                throw new KeyNotFoundException($"{entityType} with ID {entityId} not found.");

            var state = await _unitOfWork.GetRepository<StateStage, int>().GetByIdAsync(stateStageId);
            if (state == null || state.IsFinalStateForStage || state.IsFinalStateForModalityOverall || state.IsRejectionState)
            {
                throw new InvalidOperationException(
                    $"No se puede registrar la observación porque la fase ya se encuentra en estado final '{state?.Name ?? "cerrado"}'.");
            }
        }
    }
}
