using Application.Shared.Commands.InscriptionWithStudents.Handlers;
using Application.Shared.DTOs.InscriptionModalities;
using Application.Shared.DTOs.UserInscriptionModalities;
using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;
using Domain.Interfaces.Repositories;

namespace Application.Shared.Queries.InscriptionWithStudents.Handlers
{
    public class GetInscriptionWithStudentsHandler : IRequestHandler<GetInscriptionWithStudentsQuery, InscriptionWithStudentsResponseDto>
    {
        private readonly IMediator _mediator;
        private readonly ILogger<GetInscriptionWithStudentsHandler> _logger;
        private readonly IRepository<AcademicPeriod, int> _academicPeriodRepository;
        private readonly IRepository<Modality, int> _modalityRepository;
        private readonly IRepository<StateInscription, int> _stateInscriptionRepository;
        private readonly IRepository<StageModality, int> _stageModalityRepository;
        private readonly IRepository<User, int> _userRepository;
        private readonly IRepository<Evaluation, int> _evaluationRepository;
        private readonly IRepository<Document, int> _documentRepository;
        private readonly IRepository<TeachingAssignment, int> _teachingAssignmentRepository;

        public GetInscriptionWithStudentsHandler(
            IMediator mediator,
            ILogger<GetInscriptionWithStudentsHandler> logger,
            IRepository<AcademicPeriod, int> academicPeriodRepository,
            IRepository<Modality, int> modalityRepository,
            IRepository<StateInscription, int> stateInscriptionRepository,
            IRepository<StageModality, int> stageModalityRepository,
            IRepository<User, int> userRepository,
            IRepository<Evaluation, int> evaluationRepository,
            IRepository<Document, int> documentRepository,
            IRepository<TeachingAssignment, int> teachingAssignmentRepository)
        {
            _mediator = mediator;
            _logger = logger;
            _academicPeriodRepository = academicPeriodRepository;
            _modalityRepository = modalityRepository;
            _stateInscriptionRepository = stateInscriptionRepository;
            _stageModalityRepository = stageModalityRepository;
            _userRepository = userRepository;
            _evaluationRepository = evaluationRepository;
            _documentRepository = documentRepository;
            _teachingAssignmentRepository = teachingAssignmentRepository;
        }

        public async Task<InscriptionWithStudentsResponseDto> Handle(
            GetInscriptionWithStudentsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Obtener el registro de modalidad utilizando Id como int
                var inscriptionModalityQuery = new GetEntityByIdQuery<InscriptionModality, int, InscriptionModalityDto>(request.Id);
                var inscriptionModalityDto = await _mediator.Send(inscriptionModalityQuery, cancellationToken);

                if (inscriptionModalityDto == null)
                {
                    throw new KeyNotFoundException($"No se encontró el registro de modalidad con ID {request.Id}");
                }

                // 2. Obtener las entidades relacionadas
                var academicPeriod = await _academicPeriodRepository.GetByIdAsync(inscriptionModalityDto.IdAcademicPeriod);
                var modality = await _modalityRepository.GetByIdAsync(inscriptionModalityDto.IdModality);
                var stateInscription = await _stateInscriptionRepository.GetByIdAsync(inscriptionModalityDto.IdStateInscription);
                
                // Obtener la etapa de modalidad si existe
                StageModality? stageModality = null;
                if (inscriptionModalityDto.IdStageModality.HasValue)
                {
                    stageModality = await _stageModalityRepository.GetByIdAsync(inscriptionModalityDto.IdStageModality.Value);
                }

                if (academicPeriod == null || modality == null || stateInscription == null)
                {
                    throw new KeyNotFoundException($"No se encontró el periodo académico, la modalidad o el estado de inscripción asociada al registro con ID {request.Id}");
                }

                // 3. Obtener todos los estudiantes asociados a esta modalidad.
                // Para inscripciones anuladas (StatusRegister == false), incluimos los vínculos marcados con
                // ANULADO_POR_INSCRIPCION para preservar la trazabilidad en auditoría administrativa.
                var studentFilters = new Dictionary<string, string>
                {
                    { "IdInscriptionModality", request.Id.ToString() }
                };
                if (inscriptionModalityDto.StatusRegister)
                {
                    studentFilters["StatusRegister"] = "true";
                }

                var studentsQuery = new GetAllEntitiesQuery<UserInscriptionModality, int, UserInscriptionModalityDto>
                {
                    Filters = studentFilters,
                    PageNumber = 1,
                    PageSize = 0 // Contrato: PageSize <= 0 = sin paginación (los de esta inscripción)
                };

                var studentsResult = await _mediator.Send(studentsQuery, cancellationToken);

                // 4. Obtener los nombres de los estudiantes (una sola consulta por lote)
                var students = studentsResult.Items
                    .Where(s => s.StatusRegister ||
                                (!inscriptionModalityDto.StatusRegister &&
                                 string.Equals(s.OperationRegister, "ANULADO_POR_INSCRIPCION", StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                var studentUserIds = students.Select(s => s.IdUser).Distinct().ToList();
                var usersById = (await _userRepository.GetAllAsync(u => studentUserIds.Contains(u.Id)))
                    .ToDictionary(u => u.Id);
                foreach (var student in students)
                {
                    usersById.TryGetValue(student.IdUser, out var user);
                    if (user == null) _logger.LogWarning("No se encontró el usuario con Id: {IdUser}", student.IdUser);
                    if (user != null)
                    {
                        student.UserName = $"{user.FirstName} {user.LastName}";
                        student.Identification = user.Identification ?? string.Empty;
                        student.IdIdentificationType = user.IdIdentificationType;
                        student.Email = user.Email ?? string.Empty;
                        student.CurrentAcademicPeriod = user.CurrentAcademicPeriod ?? string.Empty;
                        student.CumulativeAverage = user.CumulativeAverage;
                        student.ApprovedCredits = user.ApprovedCredits;
                        student.TotalAcademicCredits = user.TotalAcademicCredits;
                    }
                }

                // 5. Calcular metadatos de edición única de compañeros y trazabilidad de anulación
                var activeStudentsCount = students.Count(s => s.StatusRegister);
                var hasUsedCompanionEdit = string.Equals(
                        inscriptionModalityDto.OperationRegister,
                        AddInscriptionCompanionsOnceCommandHandler.CompanionsAddedOnceOperation,
                        StringComparison.OrdinalIgnoreCase)
                    || await _evaluationRepository.AnyAsync(
                        e => e.EntityType == nameof(InscriptionModality)
                             && e.EntityId == request.Id
                             && e.StatusRegister
                             && e.Result == AddInscriptionCompanionsOnceCommandHandler.CompanionsAddedOnceOperation,
                        cancellationToken);

                var callerUserId = request.CurrentUser?.UserId;
                var isCallerConfirmedMember = !callerUserId.HasValue || callerUserId.Value <= 0
                    ? false
                    : students.Any(s => s.IdUser == callerUserId.Value && s.IsConfirmed && s.StatusRegister);

                var hasBlockingChildren = false;
                if (isCallerConfirmedMember &&
                    inscriptionModalityDto.StatusRegister &&
                    !inscriptionModalityDto.IsFinalRejection &&
                    !stateInscription.IsFinalStateForStage &&
                    string.Equals(stateInscription.Code, StateInscriptionCodes.Pendiente, StringComparison.OrdinalIgnoreCase) &&
                    !inscriptionModalityDto.IdStageModality.HasValue &&
                    modality.MaxStudents > 1 &&
                    !hasUsedCompanionEdit &&
                    activeStudentsCount < modality.MaxStudents)
                {
                    hasBlockingChildren =
                        await _documentRepository.AnyAsync(
                            d => d.IdInscriptionModality == request.Id && d.StatusRegister,
                            cancellationToken)
                        || await _teachingAssignmentRepository.AnyAsync(
                            ta => ta.IdInscriptionModality == request.Id && ta.StatusRegister && ta.RevocationDate == null,
                            cancellationToken);
                }

                var canAddCompanions = isCallerConfirmedMember
                    && inscriptionModalityDto.StatusRegister
                    && !inscriptionModalityDto.IsFinalRejection
                    && !stateInscription.IsFinalStateForStage
                    && string.Equals(stateInscription.Code, StateInscriptionCodes.Pendiente, StringComparison.OrdinalIgnoreCase)
                    && !inscriptionModalityDto.IdStageModality.HasValue
                    && modality.MaxStudents > 1
                    && !hasUsedCompanionEdit
                    && activeStudentsCount < modality.MaxStudents
                    && !hasBlockingChildren;

                string? cancellationReason = null;
                if (!inscriptionModalityDto.StatusRegister)
                {
                    var cancelEval = await _evaluationRepository.GetFirstOrDefaultAsync(
                        e => e.EntityType == nameof(InscriptionModality)
                             && e.EntityId == request.Id
                             && e.StatusRegister
                             && e.Result == "ANULADO",
                        cancellationToken);
                    cancellationReason = cancelEval?.Observations
                        ?? (!string.IsNullOrWhiteSpace(inscriptionModalityDto.OperationRegister)
                            ? inscriptionModalityDto.OperationRegister
                            : null);
                }

                // 6. Construir y devolver la respuesta
                return new InscriptionWithStudentsResponseDto
                {
                    InscriptionModality = inscriptionModalityDto,
                    AcademicPeriodCode = academicPeriod.Code, // Obtener el código del periodo académico
                    ModalityName = modality.Name, // Obtener el nombre de la modalidad
                    StateInscriptionName = stateInscription.Name, // Obtener el nombre del estado de inscripción
                    StateInscriptionCode = stateInscription.Code, // Código del estado de la inscripción
                    StageModalityName = stageModality?.Name, // Obtener el nombre de la etapa de modalidad
                    StageOrder = stageModality?.StageOrder, // Obtener el orden de la etapa
                    Students = students,
                    MaxSpecificObjectives = modality.MaxSpecificObjectives,
                    MaxStudents = modality.MaxStudents,
                    HasUsedCompanionEdit = hasUsedCompanionEdit,
                    CanAddCompanions = canAddCompanions,
                    CancellationReason = cancellationReason
                };
            }
            catch (KeyNotFoundException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener registro de modalidad con estudiantes: {Message}", ex.Message);
                throw;
            }
        }
    }
}