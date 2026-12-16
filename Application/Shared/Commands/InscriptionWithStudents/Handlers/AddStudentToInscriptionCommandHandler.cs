using System.Linq.Expressions;
using Application.Common.Services;
using Application.Features.Shared.Services;
using Application.Shared.DTOs.InscriptionWithStudents;
using Application.Shared.Queries.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Shared.Commands.InscriptionWithStudents.Handlers
{
    /// <summary>
    /// Agrega administrativamente (N3MGPI) un estudiante a una inscripción activa dentro del cupo
    /// de la modalidad y sincroniza los permisos progresivos acumulados hasta la fase actual.
    /// </summary>
    public class AddStudentToInscriptionCommandHandler
        : IRequestHandler<AddStudentToInscriptionCommand, InscriptionWithStudentsResponseDto>
    {
        public const string AddedByAdminOperation = "AGREGADO_ADMIN_INTEGRANTE";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IInscriptionWithStudentsRepository _inscriptionWithStudentsRepository;
        private readonly IMediator _mediator;
        private readonly ILogger<AddStudentToInscriptionCommandHandler> _logger;

        public AddStudentToInscriptionCommandHandler(
            IUnitOfWork unitOfWork,
            IInscriptionWithStudentsRepository inscriptionWithStudentsRepository,
            IMediator mediator,
            ILogger<AddStudentToInscriptionCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _inscriptionWithStudentsRepository = inscriptionWithStudentsRepository;
            _mediator = mediator;
            _logger = logger;
        }

        public async Task<InscriptionWithStudentsResponseDto> Handle(
            AddStudentToInscriptionCommand request,
            CancellationToken cancellationToken)
        {
            if (request.CurrentUser?.UserId is not int adminUserId || adminUserId <= 0)
            {
                throw new ForbiddenAccessException("Usuario administrador autenticado requerido para gestionar integrantes.");
            }

            var dto = request.Dto;
            var hasUserId = dto?.UserId is > 0;
            var trimmedIdent = dto?.Identification?.Trim();
            var hasIdentification = !string.IsNullOrWhiteSpace(trimmedIdent);

            if (!hasUserId && !hasIdentification)
            {
                throw new ValidationException(new[]
                {
                    new ValidationFailure(nameof(AddStudentToInscriptionDto.UserId), "Debe proporcionar el UserId o la identificación del estudiante.")
                });
            }

            await using (var tx = await _unitOfWork.BeginTransactionAsync(cancellationToken))
            {
                var inscription = await _inscriptionWithStudentsRepository.GetByIdForUpdateAsync(
                    request.InscriptionModalityId,
                    cancellationToken);

                if (inscription == null || !inscription.StatusRegister)
                {
                    throw new KeyNotFoundException($"No se encontró la inscripción activa con ID {request.InscriptionModalityId}.");
                }

                var stateInscription = await _unitOfWork.GetRepository<StateInscription, int>()
                    .GetByIdAsync(inscription.IdStateInscription);

                if (inscription.IsFinalRejection ||
                    stateInscription == null ||
                    stateInscription.IsRejectionState ||
                    string.Equals(stateInscription.Code, StateInscriptionCodes.Rechazado, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "No se pueden agregar integrantes a una inscripción rechazada definitivamente.");
                }

                if (await HasFinalOverallModalityStateAsync(_unitOfWork, inscription.Id, cancellationToken))
                {
                    throw new InvalidOperationException(
                        "No se pueden agregar integrantes porque la modalidad ya alcanzó un estado final global.");
                }

                var modality = await _unitOfWork.GetRepository<Modality, int>()
                    .GetByIdAsync(inscription.IdModality);
                if (modality == null || !modality.StatusRegister)
                {
                    throw new InvalidOperationException("No se encontró la modalidad activa asociada a la inscripción.");
                }

                var uimRepo = _unitOfWork.GetRepository<UserInscriptionModality, int>();
                var allLinksForInscription = (await uimRepo.GetAllAsync(
                    x => x.IdInscriptionModality == inscription.Id)).ToList();
                var activeLinks = allLinksForInscription.Where(x => x.StatusRegister).ToList();

                if (activeLinks.Count >= modality.MaxStudents)
                {
                    throw new InvalidOperationException(
                        $"La inscripción ya alcanzó el cupo máximo de {modality.MaxStudents} estudiante(s) permitido para la modalidad '{modality.Name}'.");
                }

                // Resolver el usuario objetivo
                var userRepo = _unitOfWork.GetRepository<User, int>();
                User? targetUser;
                if (hasUserId)
                {
                    targetUser = await userRepo.GetByIdAsync(dto!.UserId!.Value);
                }
                else if (dto!.IdIdentificationType is > 0)
                {
                    var idType = dto.IdIdentificationType.Value;
                    targetUser = await userRepo.GetFirstOrDefaultAsync(
                        u => u.Identification == trimmedIdent && u.IdIdentificationType == idType,
                        cancellationToken);
                }
                else
                {
                    targetUser = await userRepo.GetFirstOrDefaultAsync(
                        u => u.Identification == trimmedIdent,
                        cancellationToken);
                }

                if (targetUser == null)
                {
                    throw new KeyNotFoundException("No se encontró ningún usuario registrado con los datos indicados.");
                }

                if (!targetUser.StatusRegister)
                {
                    throw new InvalidOperationException("El estudiante seleccionado no se encuentra activo en el sistema.");
                }

                if (activeLinks.Any(x => x.IdUser == targetUser.Id))
                {
                    throw new InvalidOperationException("El estudiante ya forma parte activa de esta inscripción.");
                }

                // Verificar rol STUDENT activo
                var studentRole = await _unitOfWork.GetRepository<Role, int>()
                    .GetFirstOrDefaultAsync(r => r.Code == "STUDENT" && r.StatusRegister, cancellationToken)
                    ?? throw new InvalidOperationException("No se encontró el rol 'STUDENT' en el sistema.");

                var hasStudentRole = await _unitOfWork.GetRepository<UserRole, int>()
                    .AnyAsync(ur => ur.IdUser == targetUser.Id && ur.IdRole == studentRole.Id && ur.StatusRegister, cancellationToken);

                if (!hasStudentRole)
                {
                    throw new InvalidOperationException("El usuario seleccionado no posee el rol activo 'STUDENT'.");
                }

                // Verificar que no tenga otra inscripción activa no rechazada
                var otherActiveLinks = (await uimRepo.GetAllAsync(
                    uim => uim.IdUser == targetUser.Id &&
                           uim.StatusRegister &&
                           uim.IdInscriptionModality != inscription.Id)).ToList();

                if (otherActiveLinks.Count > 0)
                {
                    var otherInscriptionIds = otherActiveLinks.Select(x => x.IdInscriptionModality).Distinct().ToList();
                    var rejectedStateIds = (await _unitOfWork.GetRepository<StateInscription, int>()
                        .GetAllAsync(s => s.IsRejectionState || s.Code == StateInscriptionCodes.Rechazado))
                        .Select(s => s.Id)
                        .ToHashSet();

                    var hasAnotherActiveInscription = await _unitOfWork.GetRepository<InscriptionModality, int>()
                        .AnyAsync(im => otherInscriptionIds.Contains(im.Id) &&
                                        im.StatusRegister &&
                                        !im.IsFinalRejection &&
                                        !rejectedStateIds.Contains(im.IdStateInscription),
                                  cancellationToken);

                    if (hasAnotherActiveInscription)
                    {
                        throw new InvalidOperationException(
                            "El estudiante ya cuenta con otra inscripción activa de modalidad de grado.");
                    }
                }

                // Crear o reactivar el vínculo UserInscriptionModality
                var now = DateTimeOffset.UtcNow;
                var existingInactiveLink = allLinksForInscription
                    .FirstOrDefault(x => x.IdUser == targetUser.Id && !x.StatusRegister);

                if (existingInactiveLink != null)
                {
                    existingInactiveLink.StatusRegister = true;
                    existingInactiveLink.IsConfirmed = true;
                    existingInactiveLink.UpdatedAt = now;
                    existingInactiveLink.IdUserUpdatedAt = adminUserId;
                    existingInactiveLink.OperationRegister = AddedByAdminOperation;

                    await uimRepo.UpdatePartialAsync(existingInactiveLink, new Expression<Func<UserInscriptionModality, object?>>[]
                    {
                        x => x.StatusRegister,
                        x => x.IsConfirmed,
                        x => x.UpdatedAt,
                        x => x.IdUserUpdatedAt,
                        x => x.OperationRegister
                    });
                }
                else
                {
                    await uimRepo.AddAsync(new UserInscriptionModality
                    {
                        IdInscriptionModality = inscription.Id,
                        IdUser = targetUser.Id,
                        IsConfirmed = true,
                        IdUserCreatedAt = adminUserId,
                        CreatedAt = now,
                        UpdatedAt = now,
                        IdUserUpdatedAt = adminUserId,
                        StatusRegister = true,
                        OperationRegister = AddedByAdminOperation
                    });
                }

                // Sincronizar permisos progresivos acumulados hasta la fase actual (si ya tiene fase o está APROBADO/NO_APLICA)
                var isApprovedOrAutoApplied =
                    string.Equals(stateInscription.Code, StateInscriptionCodes.Aprobado, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(stateInscription.Code, StateInscriptionCodes.NoAplica, StringComparison.OrdinalIgnoreCase);

                if (inscription.IdStageModality.HasValue || isApprovedOrAutoApplied)
                {
                    StageModality? currentStage = inscription.IdStageModality.HasValue
                        ? await _unitOfWork.GetRepository<StageModality, int>().GetByIdAsync(inscription.IdStageModality.Value)
                        : null;

                    var accumulatedPermissions = PermissionAssignmentService.GetAccumulatedStudentPermissionsUpToStage(
                        modality.Code,
                        currentStage?.StageOrder ?? 1,
                        currentStage?.Code);

                    if (accumulatedPermissions.Length > 0)
                    {
                        await PermissionAssignmentService.AssignPermissionsToUsersAsync(
                            _unitOfWork,
                            new[] { targetUser.Id },
                            accumulatedPermissions,
                            adminUserId,
                            cancellationToken);
                    }
                }

                // Registrar trazabilidad en historial de observaciones
                await ObservationHistoryHelper.CreateAsync(
                    _unitOfWork,
                    entityType: nameof(InscriptionModality),
                    entityId: inscription.Id,
                    evaluatorId: adminUserId,
                    evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                    observations: $"Integrante agregado por administrador: {targetUser.FirstName} {targetUser.LastName} ({targetUser.Identification}).",
                    cancellationToken: cancellationToken,
                    result: AddedByAdminOperation,
                    requireAuditPersistence: true);

                await _unitOfWork.CommitAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "InscriptionModality Id={Id}: Admin UserId={AdminId} added student UserId={StudentId} (StageId={StageId}).",
                    inscription.Id,
                    adminUserId,
                    targetUser.Id,
                    inscription.IdStageModality);
            }

            return await _mediator.Send(
                new GetInscriptionWithStudentsQuery(request.InscriptionModalityId, request.CurrentUser),
                cancellationToken);
        }

        internal static async Task<bool> HasFinalOverallModalityStateAsync(
            IUnitOfWork unitOfWork,
            int inscriptionId,
            CancellationToken cancellationToken)
        {
            var stateStageIds = new HashSet<int>();

            var proposal = await unitOfWork.GetRepository<Proposal, int>().GetByIdAsync(inscriptionId);
            if (proposal is { StatusRegister: true }) stateStageIds.Add(proposal.IdStateStage);

            var preliminary = await unitOfWork.GetRepository<PreliminaryProject, int>().GetByIdAsync(inscriptionId);
            if (preliminary is { StatusRegister: true }) stateStageIds.Add(preliminary.IdStateStage);

            var projectFinal = await unitOfWork.GetRepository<ProjectFinal, int>().GetByIdAsync(inscriptionId);
            if (projectFinal is { StatusRegister: true }) stateStageIds.Add(projectFinal.IdStateStage);

            var presentations = await unitOfWork.GetRepository<ProjectPresentation, int>()
                .GetAllAsync(p => p.Id == inscriptionId && p.StatusRegister);
            foreach (var pres in presentations) stateStageIds.Add(pres.IdStateStage);

            var practice = await unitOfWork.GetRepository<AcademicPractice, int>().GetByIdAsync(inscriptionId);
            if (practice is { StatusRegister: true }) stateStageIds.Add(practice.IdStateStage);

            var coTerminal = await unitOfWork.GetRepository<CoTerminal, int>().GetByIdAsync(inscriptionId);
            if (coTerminal is { StatusRegister: true }) stateStageIds.Add(coTerminal.IdStateStage);

            var seminar = await unitOfWork.GetRepository<Seminar, int>().GetByIdAsync(inscriptionId);
            if (seminar is { StatusRegister: true }) stateStageIds.Add(seminar.IdStateStage);

            var article = await unitOfWork.GetRepository<ScientificArticle, int>().GetByIdAsync(inscriptionId);
            if (article is { StatusRegister: true }) stateStageIds.Add(article.IdStateStage);

            var avg = await unitOfWork.GetRepository<AcademicAverage, int>().GetByIdAsync(inscriptionId);
            if (avg is { StatusRegister: true }) stateStageIds.Add(avg.IdStateStage);

            var saberPro = await unitOfWork.GetRepository<SaberPro, int>().GetByIdAsync(inscriptionId);
            if (saberPro is { StatusRegister: true }) stateStageIds.Add(saberPro.IdStateStage);

            var entrepreneurship = await unitOfWork.GetRepository<Entrepreneurship, int>().GetByIdAsync(inscriptionId);
            if (entrepreneurship is { StatusRegister: true }) stateStageIds.Add(entrepreneurship.IdStateStage);

            if (stateStageIds.Count == 0)
                return false;

            return await unitOfWork.GetRepository<StateStage, int>()
                .AnyAsync(s => stateStageIds.Contains(s.Id) && s.IsFinalStateForModalityOverall, cancellationToken);
        }
    }
}
