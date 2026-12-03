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
    public class GetInscriptionWithStudentsByUserHandler : IRequestHandler<GetInscriptionWithStudentsByUserQuery, List<InscriptionWithStudentsResponseDto>>
    {
        private readonly IMediator _mediator;
        private readonly ILogger<GetInscriptionWithStudentsByUserHandler> _logger;
        private readonly IRepository<AcademicPeriod, int> _academicPeriodRepository;
        private readonly IRepository<Modality, int> _modalityRepository;
        private readonly IRepository<StateInscription, int> _stateInscriptionRepository;
        private readonly IRepository<User, int> _userRepository;
        private readonly IRepository<UserInscriptionModality, int> _userInscriptionModalityRepository;
        private readonly IRepository<InscriptionModality, int> _inscriptionModalityRepository;
        private readonly IRepository<Evaluation, int> _evaluationRepository;
        private readonly IRepository<Document, int> _documentRepository;
        private readonly IRepository<TeachingAssignment, int> _teachingAssignmentRepository;

        public GetInscriptionWithStudentsByUserHandler(
            IMediator mediator,
            ILogger<GetInscriptionWithStudentsByUserHandler> logger,
            IRepository<AcademicPeriod, int> academicPeriodRepository,
            IRepository<Modality, int> modalityRepository,
            IRepository<StateInscription, int> stateInscriptionRepository,
            IRepository<User, int> userRepository,
            IRepository<UserInscriptionModality, int> userInscriptionModalityRepository,
            IRepository<InscriptionModality, int> inscriptionModalityRepository,
            IRepository<Evaluation, int> evaluationRepository,
            IRepository<Document, int> documentRepository,
            IRepository<TeachingAssignment, int> teachingAssignmentRepository)
        {
            _mediator = mediator;
            _logger = logger;
            _academicPeriodRepository = academicPeriodRepository;
            _modalityRepository = modalityRepository;
            _stateInscriptionRepository = stateInscriptionRepository;
            _userRepository = userRepository;
            _userInscriptionModalityRepository = userInscriptionModalityRepository;
            _inscriptionModalityRepository = inscriptionModalityRepository;
            _evaluationRepository = evaluationRepository;
            _documentRepository = documentRepository;
            _teachingAssignmentRepository = teachingAssignmentRepository;
        }

        public async Task<List<InscriptionWithStudentsResponseDto>> Handle(
            GetInscriptionWithStudentsByUserQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Obtener todos los UserInscriptionModality del usuario específico
                var studentRegistrations = await _userInscriptionModalityRepository.GetAllAsync(
                    filter: rms => rms.IdUser == request.IdUser && rms.StatusRegister);

                if (!studentRegistrations.Any())
                {
                    return new List<InscriptionWithStudentsResponseDto>();
                }

                // 2. Obtener los IDs de las modalidades a las que está asociado el usuario
                var inscriptionModalityIds = studentRegistrations.Select(sr => sr.IdInscriptionModality).Distinct().ToList();

                // 3. Obtener todos los registros de modalidad correspondientes
                // Por defecto solo se devuelven inscripciones activas (StatusRegister == true) para que
                // inscripciones eliminadas lógicamente no bloqueen ni reaparezcan en vistas del estudiante.
                var effectiveStatus = request.Status ?? true;
                var inscriptionModalities = await _inscriptionModalityRepository.GetAllAsync(
                    filter: rm => inscriptionModalityIds.Contains(rm.Id) &&
                                  rm.StatusRegister == effectiveStatus);

                // 4. Obtener todos los estudiantes asociados a estos registros de modalidad
                var allStudentRegistrations = await _userInscriptionModalityRepository.GetAllAsync(
                    filter: rms => inscriptionModalityIds.Contains(rms.IdInscriptionModality) && rms.StatusRegister);

                // 5. Agrupar estudiantes por IdInscriptionModality
                var studentsByModality = allStudentRegistrations
                    .GroupBy(s => s.IdInscriptionModality)
                    .ToDictionary(g => g.Key, g => g.ToList());

                // 6. Obtener información relacionada (períodos académicos, modalidades, estados)
                var academicPeriodsIds = inscriptionModalities.Select(rm => rm.IdAcademicPeriod).Distinct().ToList();
                var modalitiesIds = inscriptionModalities.Select(rm => rm.IdModality).Distinct().ToList();
                var statesIds = inscriptionModalities.Select(rm => rm.IdStateInscription).Distinct().ToList();

                // Obtener entidades relacionadas
                var academicPeriods = await _academicPeriodRepository.GetAllAsync(
                    filter: ap => academicPeriodsIds.Contains(ap.Id));
                
                var modalities = await _modalityRepository.GetAllAsync(
                    filter: m => modalitiesIds.Contains(m.Id));
                
                var states = await _stateInscriptionRepository.GetAllAsync(
                    filter: s => statesIds.Contains(s.Id));

                // Diccionarios para acceso rápido
                var academicPeriodsDict = academicPeriods.ToDictionary(ap => ap.Id);
                var modalitiesDict = modalities.ToDictionary(m => m.Id);
                var statesDict = states.ToDictionary(s => s.Id);

                // 7. Obtener información de los usuarios en una sola consulta (evita N+1)
                var userIds = allStudentRegistrations.Select(s => s.IdUser).Distinct().ToList();
                var users = userIds.Count > 0
                    ? (await _userRepository.GetAllAsync(u => userIds.Contains(u.Id))).ToDictionary(u => u.Id)
                    : new Dictionary<int, User>();

                var loadedInscriptionIds = inscriptionModalities.Select(im => im.Id).Distinct().ToList();
                var editedOnceIds = loadedInscriptionIds.Count > 0
                    ? (await _evaluationRepository.GetAllAsync(
                            e => e.EntityType == nameof(InscriptionModality)
                                 && loadedInscriptionIds.Contains(e.EntityId)
                                 && e.StatusRegister
                                 && e.Result == AddInscriptionCompanionsOnceCommandHandler.CompanionsAddedOnceOperation))
                        .Select(e => e.EntityId)
                        .ToHashSet()
                    : new HashSet<int>();

                var idsWithDocsOrTeachers = new HashSet<int>();
                if (loadedInscriptionIds.Count > 0)
                {
                    var docIds = (await _documentRepository.GetAllAsync(
                        d => d.IdInscriptionModality.HasValue
                             && loadedInscriptionIds.Contains(d.IdInscriptionModality.Value)
                             && d.StatusRegister))
                        .Select(d => d.IdInscriptionModality!.Value);
                    var teacherIds = (await _teachingAssignmentRepository.GetAllAsync(
                        ta => loadedInscriptionIds.Contains(ta.IdInscriptionModality) && ta.StatusRegister && ta.RevocationDate == null))
                        .Select(ta => ta.IdInscriptionModality);
                    idsWithDocsOrTeachers.UnionWith(docIds);
                    idsWithDocsOrTeachers.UnionWith(teacherIds);
                }

                // 8. Construir la respuesta para cada modalidad
                var resultItems = new List<InscriptionWithStudentsResponseDto>();
                var orderedInscriptionModalities = inscriptionModalities
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id);
                
                foreach (var inscriptionModality in orderedInscriptionModalities)
                {
                    academicPeriodsDict.TryGetValue(inscriptionModality.IdAcademicPeriod, out var academicPeriod);
                    modalitiesDict.TryGetValue(inscriptionModality.IdModality, out var modality);
                    statesDict.TryGetValue(inscriptionModality.IdStateInscription, out var stateInscription);

                    if (academicPeriod == null || modality == null || stateInscription == null)
                    {
                        _logger.LogWarning($"Datos faltantes para el registro de modalidad con ID {inscriptionModality.Id}");
                        continue;
                    }

                    // Crear DTO para el registro de modalidad
                    var inscriptionModalityDto = new InscriptionModalityDto
                    {
                        Id = inscriptionModality.Id,
                        IdModality = inscriptionModality.IdModality,
                        IdStateInscription = inscriptionModality.IdStateInscription,
                        IdAcademicPeriod = inscriptionModality.IdAcademicPeriod,
                        IdStageModality = inscriptionModality.IdStageModality,
                        IsFinalRejection = inscriptionModality.IsFinalRejection,
                        ApprovalDate = inscriptionModality.ApprovalDate,
                        Observations = inscriptionModality.Observations,
                        CreatedAt = inscriptionModality.CreatedAt,
                        UpdatedAt = inscriptionModality.UpdatedAt,
                        OperationRegister = inscriptionModality.OperationRegister,
                        StatusRegister = inscriptionModality.StatusRegister
                    };

                    // Obtener estudiantes de esta modalidad
                    studentsByModality.TryGetValue(inscriptionModality.Id, out var studentsForModality);
                    var studentDtos = new List<UserInscriptionModalityDto>();

                    if (studentsForModality != null)
                    {
                        foreach (var student in studentsForModality)
                        {
                            var studentDto = new UserInscriptionModalityDto
                            {
                                Id = student.Id,
                                IdInscriptionModality = student.IdInscriptionModality,
                                IdUser = student.IdUser,
                                IsConfirmed = student.IsConfirmed,
                                UserName = "Usuario no encontrado",
                                UpdatedAt = student.UpdatedAt,
                                StatusRegister = student.StatusRegister
                            };
                            
                            if (users.TryGetValue(student.IdUser, out var user))
                            {
                                studentDto.UserName = $"{user.FirstName} {user.LastName}";
                                studentDto.Identification = user.Identification ?? string.Empty;
                                studentDto.IdIdentificationType = user.IdIdentificationType;
                                studentDto.Email = user.Email ?? string.Empty;
                                studentDto.CurrentAcademicPeriod = user.CurrentAcademicPeriod ?? string.Empty;
                                studentDto.CumulativeAverage = user.CumulativeAverage;
                                studentDto.ApprovedCredits = user.ApprovedCredits;
                                studentDto.TotalAcademicCredits = user.TotalAcademicCredits;
                            }

                            studentDtos.Add(studentDto);
                        }
                    }

                    var hasUsedCompanionEdit = string.Equals(
                            inscriptionModality.OperationRegister,
                            AddInscriptionCompanionsOnceCommandHandler.CompanionsAddedOnceOperation,
                            StringComparison.OrdinalIgnoreCase)
                        || editedOnceIds.Contains(inscriptionModality.Id);

                    var isCallerConfirmedMember = studentDtos.Any(s => s.IdUser == request.IdUser && s.IsConfirmed && s.StatusRegister);
                    var canAddCompanions = isCallerConfirmedMember
                        && inscriptionModality.StatusRegister
                        && !inscriptionModality.IsFinalRejection
                        && !stateInscription.IsFinalStateForStage
                        && string.Equals(stateInscription.Code, StateInscriptionCodes.Pendiente, StringComparison.OrdinalIgnoreCase)
                        && !inscriptionModality.IdStageModality.HasValue
                        && modality.MaxStudents > 1
                        && !hasUsedCompanionEdit
                        && studentDtos.Count < modality.MaxStudents
                        && !idsWithDocsOrTeachers.Contains(inscriptionModality.Id);

                    // Añadir la modalidad completa a la respuesta
                    resultItems.Add(new InscriptionWithStudentsResponseDto
                    {
                        InscriptionModality = inscriptionModalityDto,
                        AcademicPeriodCode = academicPeriod.Code,
                        ModalityName = modality.Name,
                        StateInscriptionName = stateInscription.Name,
                        StateInscriptionCode = stateInscription.Code, // Código del estado de la inscripción
                        Students = studentDtos,
                        MaxSpecificObjectives = modality.MaxSpecificObjectives,
                        MaxStudents = modality.MaxStudents,
                        HasUsedCompanionEdit = hasUsedCompanionEdit,
                        CanAddCompanions = canAddCompanions
                    });
                }

                return resultItems;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener registros de modalidad por usuario: {Message}", ex.Message);
                throw;
            }
        }
    }
}