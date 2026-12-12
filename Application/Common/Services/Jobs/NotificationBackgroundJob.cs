using Application.Common.Services.Jobs;
using Domain.Entities;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services.Notifications;
using Domain.Interfaces.Services.Notifications.Builders;
using Domain.Interfaces.Services.Notifications.Dispatcher;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Application.Common.Services.Jobs
{
    /// <summary>
    /// Puente entre Hangfire (background jobs) y NotificationDispatcher (notificaciones).
    /// Cada método typed obtiene la entidad del repositorio y delega al dispatcher.
    /// Crea un IServiceScope por cada job para resolver repositorios con DI correctamente.
    /// </summary>
    public class NotificationBackgroundJob : INotificationBackgroundJob
    {
        private readonly INotificationDispatcher _dispatcher;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<NotificationBackgroundJob> _logger;

        public NotificationBackgroundJob(
            INotificationDispatcher dispatcher,
            IServiceProvider serviceProvider,
            ILogger<NotificationBackgroundJob> logger)
        {
            _dispatcher = dispatcher;
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        public async Task HandleEntityCreationAsync<T, TId>(TId id) where T : BaseEntity<TId> where TId : struct
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<T, TId>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for type {EntityType}", typeof(T).Name);
                    return;
                }

                var entity = await repository.GetByIdAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Entity {EntityType} with ID {Id} not found during background processing", typeof(T).Name, id);
                    return;
                }

                await _dispatcher.DispatchEntityCreationAsync<T, TId>(entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing creation job for {EntityType} ID {Id}", typeof(T).Name, id);
                throw;
            }
        }


        public Task HandleProposalCreationAsync(int proposalId) => HandleEntityCreationAsync<Proposal, int>(proposalId);
        
        public Task HandleTeachingAssignmentCreationAsync(int assignmentId) => HandleEntityCreationAsync<TeachingAssignment, int>(assignmentId);

        public Task HandleUserCreationAsync(int userId) => HandleEntityCreationAsync<User, int>(userId);

        public async Task HandleProposalChangeAsync(int proposalId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<Proposal, int>>();
                
                if (repository == null)
                {
                     _logger.LogError("Repository not found for Proposal");
                     return;
                }

                var entity = await repository.GetByIdAsync(proposalId);
                if (entity == null)
                {
                    _logger.LogWarning("Proposal with ID {Id} not found during background processing", proposalId);
                    return;
                }

                var oldEntity = new Proposal { Id = proposalId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<Proposal, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing proposal change job for ID {Id}", proposalId);
                throw;
            }
        }

        public async Task HandleTeachingAssignmentChangeAsync(int assignmentId, int oldTeacherId)
        {
             try
            {
                var repository = _serviceProvider.GetService<IRepository<TeachingAssignment, int>>();
                
                if (repository == null)
                {
                     _logger.LogError("Repository not found for TeachingAssignment");
                     return;
                }

                var entity = await repository.GetByIdAsync(assignmentId);
                if (entity == null)
                {
                    _logger.LogWarning("TeachingAssignment with ID {Id} not found during background processing", assignmentId);
                    return;
                }

                var oldEntity = new TeachingAssignment { Id = assignmentId, IdTeacher = oldTeacherId };
                await _dispatcher.DispatchEntityChangeAsync<TeachingAssignment, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing teaching assignment change job for ID {Id}", assignmentId);
                throw;
            }
        }

        public async Task HandleAcademicPracticeChangeAsync(int practiceId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<AcademicPractice, int>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for AcademicPractice");
                    return;
                }

                var entity = await repository.GetByIdAsync(practiceId);
                if (entity == null)
                {
                    _logger.LogWarning("AcademicPractice with ID {Id} not found during background processing", practiceId);
                    return;
                }

                var oldEntity = new AcademicPractice { Id = practiceId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<AcademicPractice, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing academic practice change job for ID {Id}", practiceId);
                throw;
            }
        }

        public async Task HandlePreliminaryProjectChangeAsync(int preliminaryId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<PreliminaryProject, int>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for PreliminaryProject");
                    return;
                }

                var entity = await repository.GetByIdAsync(preliminaryId);
                if (entity == null)
                {
                    _logger.LogWarning("PreliminaryProject with ID {Id} not found during background processing", preliminaryId);
                    return;
                }

                var oldEntity = new PreliminaryProject { Id = preliminaryId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<PreliminaryProject, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing preliminary project change job for ID {Id}", preliminaryId);
                throw;
            }
        }

        public async Task HandleProjectFinalChangeAsync(int projectFinalId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<ProjectFinal, int>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for ProjectFinal");
                    return;
                }

                var entity = await repository.GetByIdAsync(projectFinalId);
                if (entity == null)
                {
                    _logger.LogWarning("ProjectFinal with ID {Id} not found during background processing", projectFinalId);
                    return;
                }

                var oldEntity = new ProjectFinal { Id = projectFinalId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<ProjectFinal, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing project final change job for ID {Id}", projectFinalId);
                throw;
            }
        }

        public async Task HandleProjectPresentationChangeAsync(int presentationId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<ProjectPresentation, int>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for ProjectPresentation");
                    return;
                }

                var entity = await repository.GetByIdAsync(presentationId);
                if (entity == null)
                {
                    _logger.LogWarning("ProjectPresentation with ID {Id} not found during background processing", presentationId);
                    return;
                }

                var oldEntity = new ProjectPresentation { Id = presentationId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<ProjectPresentation, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing project presentation change job for ID {Id}", presentationId);
                throw;
            }
        }

        public async Task HandleInscriptionChangeAsync(int inscriptionId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<InscriptionModality, int>>();

                if (repository == null)
                {
                    _logger.LogError("Repository not found for InscriptionModality");
                    return;
                }

                var entity = await repository.GetByIdAsync(inscriptionId);
                if (entity == null)
                {
                    _logger.LogWarning("InscriptionModality with ID {Id} not found during background processing", inscriptionId);
                    return;
                }

                var oldEntity = new InscriptionModality { Id = inscriptionId, IdStateInscription = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<InscriptionModality, int>(oldEntity, entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing inscription change job for ID {Id}", inscriptionId);
                throw;
            }
        }


        public Task HandleInscriptionCreationAsync(int inscriptionId) => HandleEntityCreationAsync<InscriptionModality, int>(inscriptionId);

        public Task HandleUserInscriptionInvitationAsync(int userInscriptionModalityId) =>
            HandleEntityCreationAsync<UserInscriptionModality, int>(userInscriptionModalityId);

        public async Task HandleCoTerminalChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<CoTerminal, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new CoTerminal { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<CoTerminal, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing CoTerminal change job"); throw; }
        }

        public async Task HandleSeminarChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<Seminar, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new Seminar { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<Seminar, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing Seminar change job"); throw; }
        }

        public async Task HandleSaberProChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<SaberPro, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new SaberPro { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<SaberPro, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing SaberPro change job"); throw; }
        }

        public async Task HandleScientificArticleChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<ScientificArticle, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new ScientificArticle { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<ScientificArticle, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing ScientificArticle change job"); throw; }
        }

        public async Task HandleEntrepreneurshipChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<Entrepreneurship, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new Entrepreneurship { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<Entrepreneurship, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing Entrepreneurship change job"); throw; }
        }

        /// <summary>
        /// Notifica a los estudiantes de la inscripción una nueva observación de
        /// acompañamiento docente (ADVISOR_OBSERVATION_ADDED). No cambia estado.
        /// </summary>
        public async Task HandleAdvisorObservationAddedAsync(int evaluationId)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var scopedProvider = scope.ServiceProvider;

                var evalRepo = scopedProvider.GetRequiredService<IRepository<Evaluation, int>>();
                var evaluation = await evalRepo.GetByIdAsync(evaluationId);
                if (evaluation == null) return;

                var inscriptionRepo = scopedProvider.GetRequiredService<IRepository<InscriptionModality, int>>();
                var inscription = await inscriptionRepo.GetByIdAsync(evaluation.EntityId);
                if (inscription == null) return;

                var studentData = scopedProvider.GetRequiredService<IStudentDataService>();
                var (studentNames, studentEmails, _) =
                    await studentData.GetStudentDataByInscriptionAsync(inscription.Id);

                var modalityRepo = scopedProvider.GetRequiredService<IRepository<Modality, int>>();
                var modality = await modalityRepo.GetByIdAsync(inscription.IdModality);

                var phaseLabel = await ResolvePhaseLabelAsync(scopedProvider, evaluation.EntityType, evaluation.EntityId);

                var queue = scopedProvider.GetRequiredService<IEmailNotificationQueueService>();
                queue.EnqueueEventNotification("ADVISOR_OBSERVATION_ADDED", new Dictionary<string, object>
                {
                    ["InscriptionModalityId"] = inscription.Id,
                    ["StudentNames"] = studentNames,
                    ["StudentEmails"] = studentEmails,
                    ["ModalityName"] = modality?.Name ?? "Modalidad",
                    ["Phase"] = phaseLabel,
                    ["SubmissionDate"] = evaluation.CreatedAt,
                    ["EvaluationResult"] = evaluation.Result ?? string.Empty,
                    ["Observations"] = evaluation.Observations ?? string.Empty,
                    ["TopAccentColor"] = "#0E7490"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing advisor observation job for evaluation {Id}", evaluationId);
                throw;
            }
        }

        private static async Task<string> ResolvePhaseLabelAsync(
            IServiceProvider provider, string entityType, int entityId)
        {
            var stateStageId = entityType switch
            {
                nameof(Proposal) => (await provider.GetRequiredService<IRepository<Proposal, int>>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(PreliminaryProject) => (await provider.GetRequiredService<IRepository<PreliminaryProject, int>>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(ProjectFinal) => (await provider.GetRequiredService<IRepository<ProjectFinal, int>>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                nameof(Entrepreneurship) => (await provider.GetRequiredService<IRepository<Entrepreneurship, int>>().GetByIdAsync(entityId))?.IdStateStage ?? 0,
                _ => 0
            };

            if (stateStageId <= 0) return entityType;
            var state = await provider.GetRequiredService<IRepository<StateStage, int>>().GetByIdAsync(stateStageId);
            return state?.Name ?? entityType;
        }

        public async Task HandleAcademicAverageChangeAsync(int entityId, int oldStateId)
        {
            try
            {
                var repository = _serviceProvider.GetService<IRepository<AcademicAverage, int>>();
                if (repository == null) return;
                var entity = await repository.GetByIdAsync(entityId);
                if (entity == null) return;
                var oldEntity = new AcademicAverage { Id = entityId, IdStateStage = oldStateId };
                await _dispatcher.DispatchEntityChangeAsync<AcademicAverage, int>(oldEntity, entity);
            }
            catch (Exception ex) { _logger.LogError(ex, "Error processing AcademicAverage change job"); throw; }
        }
    }
}
