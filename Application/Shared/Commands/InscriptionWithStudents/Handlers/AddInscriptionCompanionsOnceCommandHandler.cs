using System.Linq.Expressions;
using Application.Common.Services;
using Application.Common.Services.Jobs;
using Application.Shared.DTOs.InscriptionWithStudents;
using Application.Shared.Queries.InscriptionWithStudents;
using Domain.Common.Users;
using Domain.Constants;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services;
using Domain.Interfaces.Services.Jobs;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Shared.Commands.InscriptionWithStudents.Handlers
{
    /// <summary>
    /// Permite al estudiante confirmado de una inscripción activa en estado PENDIENTE
    /// editar por ÚNICA VEZ su registro para agregar compañero(s) dentro del cupo máximo
    /// parametrizado en la modalidad (Modality.MaxStudents).
    /// </summary>
    public class AddInscriptionCompanionsOnceCommandHandler
        : IRequestHandler<AddInscriptionCompanionsOnceCommand, InscriptionWithStudentsResponseDto>
    {
        public const string CompanionsAddedOnceOperation = "COMPANIONS_ADDED_ONCE";
        public const string AddedByStudentOnceLinkOperation = "ADDED_BY_STUDENT_ONCE";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IInscriptionWithStudentsRepository _inscriptionWithStudentsRepository;
        private readonly IUserService _userService;
        private readonly IJobEnqueuer _jobEnqueuer;
        private readonly IMediator _mediator;
        private readonly ILogger<AddInscriptionCompanionsOnceCommandHandler> _logger;

        public AddInscriptionCompanionsOnceCommandHandler(
            IUnitOfWork unitOfWork,
            IInscriptionWithStudentsRepository inscriptionWithStudentsRepository,
            IUserService userService,
            IJobEnqueuer jobEnqueuer,
            IMediator mediator,
            ILogger<AddInscriptionCompanionsOnceCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _inscriptionWithStudentsRepository = inscriptionWithStudentsRepository;
            _userService = userService;
            _jobEnqueuer = jobEnqueuer;
            _mediator = mediator;
            _logger = logger;
        }

        public async Task<InscriptionWithStudentsResponseDto> Handle(
            AddInscriptionCompanionsOnceCommand request,
            CancellationToken cancellationToken)
        {
            if (request.CurrentUser?.UserId is not int currentUserId || currentUserId <= 0)
                throw new ForbiddenAccessException("Usuario autenticado requerido para editar compañeros de la modalidad.");

            if (request.Dto?.Students == null || request.Dto.Students.Count == 0)
            {
                throw new ValidationException(new[]
                {
                    new ValidationFailure("Students", "Debes indicar al menos un compañero para agregar a la modalidad.")
                });
            }

            var normalizedStudents = request.Dto.Students
                .Select(s => new UserInscriptionModalityCreateDto
                {
                    IdIdentificationType = s.IdIdentificationType,
                    Identification = (s.Identification ?? string.Empty).Trim()
                })
                .ToList();

            var repeatedIdentifications = normalizedStudents
                .GroupBy(s => new { s.IdIdentificationType, s.Identification })
                .Where(g => g.Count() > 1)
                .Select(g => g.Key.Identification)
                .ToList();

            if (repeatedIdentifications.Count > 0)
            {
                throw new InvalidOperationException(
                    $"No se puede repetir el compañero con identificación: {string.Join(", ", repeatedIdentifications)}.");
            }

            var invitedLinksForNotification = new List<UserInscriptionModality>();

            await using (var tx = await _unitOfWork.BeginTransactionAsync(cancellationToken))
            {
                var inscription = await _inscriptionWithStudentsRepository.GetByIdForUpdateAsync(
                    request.InscriptionModalityId,
                    cancellationToken);

                if (inscription == null || !inscription.StatusRegister)
                    throw new KeyNotFoundException($"No se encontró la inscripción activa con ID {request.InscriptionModalityId}.");

                var uimRepo = _unitOfWork.GetRepository<UserInscriptionModality, int>();
                var allLinksForInscription = (await uimRepo.GetAllAsync(
                    x => x.IdInscriptionModality == inscription.Id)).ToList();

                var activeLinks = allLinksForInscription.Where(x => x.StatusRegister).ToList();

                // Solo un integrante activo y confirmado de la inscripción puede ejecutar esta adición única
                var callerLink = activeLinks.FirstOrDefault(x => x.IdUser == currentUserId && x.IsConfirmed);
                if (callerLink == null)
                {
                    throw new ForbiddenAccessException(
                        "Solo un estudiante titular confirmado de esta inscripción puede agregar compañeros.");
                }

                // Verificar estado PENDIENTE y ausencia de avance posterior
                var state = await _unitOfWork.GetRepository<StateInscription, int>().GetByIdAsync(inscription.IdStateInscription);
                if (state == null ||
                    state.IsFinalStateForStage ||
                    inscription.IsFinalRejection ||
                    !string.Equals(state.Code, StateInscriptionCodes.Pendiente, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Solo es posible agregar compañeros mientras la solicitud de modalidad se encuentra en estado Pendiente de revisión.");
                }

                if (inscription.IdStageModality.HasValue)
                {
                    throw new InvalidOperationException(
                        "No se pueden agregar compañeros porque la modalidad ya inició una fase posterior.");
                }

                var hasDocuments = await _unitOfWork.GetRepository<Document, int>()
                    .AnyAsync(d => d.IdInscriptionModality == inscription.Id && d.StatusRegister, cancellationToken);
                var hasTeachers = await _unitOfWork.GetRepository<TeachingAssignment, int>()
                    .AnyAsync(ta => ta.IdInscriptionModality == inscription.Id && ta.StatusRegister && ta.RevocationDate == null, cancellationToken);
                if (hasDocuments || hasTeachers)
                {
                    throw new InvalidOperationException(
                        "No se pueden agregar compañeros porque la inscripción ya registra documentos o docentes asociados.");
                }

                // Regla de negocio: proceso permitido UNA SOLA VEZ por inscripción
                var evalRepo = _unitOfWork.GetRepository<Evaluation, int>();
                var alreadyEdited = string.Equals(
                        inscription.OperationRegister,
                        CompanionsAddedOnceOperation,
                        StringComparison.OrdinalIgnoreCase)
                    || await evalRepo.AnyAsync(
                        e => e.EntityType == nameof(InscriptionModality)
                             && e.EntityId == inscription.Id
                             && e.StatusRegister
                             && e.Result == CompanionsAddedOnceOperation,
                        cancellationToken);

                if (alreadyEdited)
                {
                    throw new InvalidOperationException(
                        "Solo se permite editar la inscripción para agregar compañeros una única vez, y este proceso ya fue utilizado.");
                }

                // Validar cupos según la modalidad seleccionada
                var modality = await _unitOfWork.GetRepository<Modality, int>().GetByIdAsync(inscription.IdModality);
                if (modality == null || !modality.StatusRegister)
                    throw new InvalidOperationException($"No se encontró la modalidad activa asociada a la inscripción.");

                if (modality.MaxStudents <= 1)
                {
                    throw new InvalidOperationException(
                        $"La modalidad '{modality.Name}' es individual (máximo 1 estudiante) y no permite agregar compañeros.");
                }

                var availableSlots = modality.MaxStudents - activeLinks.Count;
                if (availableSlots <= 0)
                {
                    throw new InvalidOperationException(
                        $"La inscripción ya alcanzó el cupo máximo de {modality.MaxStudents} estudiantes permitido para la modalidad '{modality.Name}'.");
                }

                if (normalizedStudents.Count > availableSlots)
                {
                    throw new InvalidOperationException(
                        $"Solo puedes agregar hasta {availableSlots} compañero(s) adicional(es); la modalidad '{modality.Name}' permite un máximo total de {modality.MaxStudents} estudiantes.");
                }

                // Resolver y validar cada compañero a invitar
                var resolvedUsers = new List<(UserInscriptionModalityCreateDto Input, UserIdentificationResult UserInfo)>();
                foreach (var studentInput in normalizedStudents)
                {
                    var identResult = await _userService.GetUserIdByIdentification(
                        studentInput.IdIdentificationType,
                        studentInput.Identification);

                    if (identResult == null || identResult.Id <= 0)
                    {
                        throw new KeyNotFoundException(
                            $"No se encontró ningún estudiante registrado con identificación '{studentInput.Identification}'.");
                    }

                    if (activeLinks.Any(x => x.IdUser == identResult.Id))
                    {
                        throw new InvalidOperationException(
                            $"El estudiante con identificación '{studentInput.Identification}' ya forma parte de esta inscripción.");
                    }

                    resolvedUsers.Add((studentInput, identResult));
                }

                // Verificar por UserId que no venga el mismo usuario con distinto tipo de documento
                if (resolvedUsers.Select(x => x.UserInfo.Id).Distinct().Count() != resolvedUsers.Count)
                {
                    throw new InvalidOperationException("No se puede incluir dos veces al mismo estudiante.");
                }

                var candidateUserIds = resolvedUsers.Select(x => x.UserInfo.Id).ToList();
                var activeUsersById = (await _unitOfWork.GetRepository<User, int>()
                        .GetAllAsync(u => candidateUserIds.Contains(u.Id) && u.StatusRegister))
                    .ToDictionary(u => u.Id);

                var studentRole = await _unitOfWork.GetRepository<Role, int>()
                    .GetFirstOrDefaultAsync(r => r.Code == "STUDENT" && r.StatusRegister, cancellationToken)
                    ?? throw new InvalidOperationException("No se encontró el rol 'STUDENT' en el sistema.");

                var candidateRoles = (await _unitOfWork.GetRepository<UserRole, int>()
                        .GetAllAsync(ur => candidateUserIds.Contains(ur.IdUser) && ur.IdRole == studentRole.Id && ur.StatusRegister))
                    .Select(ur => ur.IdUser)
                    .ToHashSet();

                var inscriptionRepo = _unitOfWork.GetRepository<InscriptionModality, int>();
                var allConfirmedCandidateLinks = (await uimRepo.GetAllAsync(
                    ui => candidateUserIds.Contains(ui.IdUser) && ui.StatusRegister && ui.IsConfirmed)).ToList();

                var activeConfirmedCandidateInscriptionIds = allConfirmedCandidateLinks.Count > 0
                    ? (await inscriptionRepo.GetAllAsync(
                            im => allConfirmedCandidateLinks.Select(x => x.IdInscriptionModality).Distinct().Contains(im.Id)
                                  && im.StatusRegister
                                  && !im.IsFinalRejection))
                        .Select(im => im.Id)
                        .ToHashSet()
                    : new HashSet<int>();

                var busyCandidateUserIds = allConfirmedCandidateLinks
                    .Where(ui => activeConfirmedCandidateInscriptionIds.Contains(ui.IdInscriptionModality))
                    .Select(ui => ui.IdUser)
                    .ToHashSet();

                foreach (var (input, userInfo) in resolvedUsers)
                {
                    if (!activeUsersById.ContainsKey(userInfo.Id) || !candidateRoles.Contains(userInfo.Id))
                    {
                        throw new InvalidOperationException(
                            $"El usuario con identificación '{input.Identification}' no está activo o no posee el rol 'STUDENT'.");
                    }

                    if (busyCandidateUserIds.Contains(userInfo.Id))
                    {
                        throw new InvalidOperationException(
                            $"El estudiante con identificación '{input.Identification}' ya tiene una inscripción activa confirmada en el sistema.");
                    }
                }

                var now = DateTimeOffset.UtcNow;
                var inactiveLinksByUserId = allLinksForInscription
                    .Where(x => !x.StatusRegister)
                    .GroupBy(x => x.IdUser)
                    .ToDictionary(g => g.Key, g => g.First());

                foreach (var (_, userInfo) in resolvedUsers)
                {
                    // Si ya existía una fila inactiva (ej. invitación previa rechazada), reactivarla para respetar UNIQUE(IdInscriptionModality, IdUser)
                    if (inactiveLinksByUserId.TryGetValue(userInfo.Id, out var existingInactiveLink))
                    {
                        existingInactiveLink.StatusRegister = true;
                        existingInactiveLink.IsConfirmed = false;
                        existingInactiveLink.UpdatedAt = now;
                        existingInactiveLink.IdUserUpdatedAt = currentUserId;
                        existingInactiveLink.OperationRegister = AddedByStudentOnceLinkOperation;

                        await uimRepo.UpdatePartialAsync(existingInactiveLink, new Expression<Func<UserInscriptionModality, object?>>[]
                        {
                            x => x.StatusRegister,
                            x => x.IsConfirmed,
                            x => x.UpdatedAt,
                            x => x.IdUserUpdatedAt,
                            x => x.OperationRegister
                        });

                        invitedLinksForNotification.Add(existingInactiveLink);
                    }
                    else
                    {
                        var newLink = new UserInscriptionModality
                        {
                            IdInscriptionModality = inscription.Id,
                            IdUser = userInfo.Id,
                            IsConfirmed = false,
                            IdUserCreatedAt = currentUserId,
                            CreatedAt = now,
                            UpdatedAt = now,
                            IdUserUpdatedAt = currentUserId,
                            StatusRegister = true,
                            OperationRegister = AddedByStudentOnceLinkOperation
                        };

                        await uimRepo.AddAsync(newLink);
                        invitedLinksForNotification.Add(newLink);
                    }
                }

                // Marcar uso definitivo de la edición única en InscriptionModality + trazabilidad en Evaluation
                inscription.UpdatedAt = now;
                inscription.IdUserUpdatedAt = currentUserId;
                inscription.OperationRegister = CompanionsAddedOnceOperation;

                await inscriptionRepo.UpdatePartialAsync(inscription, new Expression<Func<InscriptionModality, object?>>[]
                {
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });

                var addedSummary = string.Join(
                    ", ",
                    resolvedUsers.Select(r => $"{r.UserInfo.UserName} ({r.Input.Identification})"));

                await ObservationHistoryHelper.CreateAsync(
                    _unitOfWork,
                    entityType: nameof(InscriptionModality),
                    entityId: inscription.Id,
                    evaluatorId: currentUserId,
                    evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                    observations: $"Adición única de compañero(s) realizada por el estudiante: {addedSummary}",
                    cancellationToken: cancellationToken,
                    result: CompanionsAddedOnceOperation,
                    requireAuditPersistence: true);

                await _unitOfWork.CommitAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "InscriptionModality Id={Id}: Student UserId={UserId} used 1-time companion addition ({Count} companion(s) invited).",
                    inscription.Id,
                    currentUserId,
                    invitedLinksForNotification.Count);
            }

            // Encolar notificación INSCRIPTION_COSTUDENT_INVITED únicamente para los nuevos compañeros invitados (post-commit)
            foreach (var link in invitedLinksForNotification)
            {
                try
                {
                    _jobEnqueuer.Enqueue<INotificationBackgroundJob>(x =>
                        x.HandleUserInscriptionInvitationAsync(link.Id));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error al encolar notificación de invitación para UserInscriptionModality Id={LinkId} (InscriptionId={InscriptionId})",
                        link.Id,
                        request.InscriptionModalityId);
                }
            }

            return await _mediator.Send(
                new GetInscriptionWithStudentsQuery(request.InscriptionModalityId, request.CurrentUser),
                cancellationToken);
        }
    }
}
