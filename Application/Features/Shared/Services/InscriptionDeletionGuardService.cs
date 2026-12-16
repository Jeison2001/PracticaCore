using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Repositories;

namespace Application.Features.Shared.Services
{
    /// <summary>
    /// Resultado interno de evaluación de elegibilidad e impacto para borrado lógico en cascada
    /// de una inscripción de modalidad.
    /// </summary>
    public sealed record InscriptionDeletionEvaluation(
        InscriptionDeletionEligibilityDto Eligibility,
        InscriptionModality Inscription,
        Modality? Modality,
        StateInscription? StateInscription,
        IReadOnlyList<BaseEntity<int>> ActiveExtensions);

    /// <summary>
    /// Evalúa elegibilidad (existencia + StatusRegister activo) y calcula el resumen de impacto
    /// en cascada para la anulación administrativa (N3MGPE) de una inscripción de modalidad,
    /// sin restricción de etapa.
    /// </summary>
    public static class InscriptionDeletionGuardService
    {
        public static readonly HashSet<string> ModalityEvaluationEntityTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            nameof(InscriptionModality),
            nameof(Proposal),
            nameof(PreliminaryProject),
            nameof(ProjectFinal),
            nameof(ProjectPresentation),
            nameof(AcademicPractice),
            nameof(CoTerminal),
            nameof(Seminar),
            nameof(ScientificArticle),
            nameof(Entrepreneurship),
            nameof(AcademicAverage),
            nameof(SaberPro)
        };

        public static async Task<InscriptionDeletionEvaluation> EvaluateAsync(
            IUnitOfWork unitOfWork,
            int inscriptionModalityId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var inscriptionRepo = unitOfWork.GetRepository<InscriptionModality, int>();
            var inscription = await inscriptionRepo.GetByIdAsync(inscriptionModalityId);
            if (inscription == null)
                throw new KeyNotFoundException($"No se encontró la inscripción de modalidad con ID {inscriptionModalityId}.");

            var modality = await unitOfWork.GetRepository<Modality, int>().GetByIdAsync(inscription.IdModality);
            var stateInscription = await unitOfWork.GetRepository<StateInscription, int>().GetByIdAsync(inscription.IdStateInscription);
            StageModality? stageModality = inscription.IdStageModality.HasValue
                ? await unitOfWork.GetRepository<StageModality, int>().GetByIdAsync(inscription.IdStageModality.Value)
                : null;

            var blockingReasons = new List<string>();
            if (!inscription.StatusRegister)
            {
                blockingReasons.Add("Esta inscripción ya se encuentra eliminada/inactiva.");
            }

            var stateCode = stateInscription?.Code;
            var isApprovedOrAutoApplied =
                string.Equals(stateCode, StateInscriptionCodes.Aprobado, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(stateCode, StateInscriptionCodes.NoAplica, StringComparison.OrdinalIgnoreCase);

            var activeExtensions = new List<BaseEntity<int>>();
            var hasDownstreamProgress = stageModality != null && stageModality.StageOrder > 1;
            var stateStageRepo = unitOfWork.GetRepository<StateStage, int>();

            // Extensiones de Proyecto de Grado
            var proposal = await unitOfWork.GetRepository<Proposal, int>().GetByIdAsync(inscriptionModalityId);
            if (proposal != null && proposal.StatusRegister)
            {
                activeExtensions.Add(proposal);
                hasDownstreamProgress = true;
            }

            var preliminary = await unitOfWork.GetRepository<PreliminaryProject, int>().GetByIdAsync(inscriptionModalityId);
            if (preliminary != null && preliminary.StatusRegister)
            {
                activeExtensions.Add(preliminary);
                hasDownstreamProgress = true;
            }

            var projectFinal = await unitOfWork.GetRepository<ProjectFinal, int>().GetByIdAsync(inscriptionModalityId);
            if (projectFinal != null && projectFinal.StatusRegister)
            {
                activeExtensions.Add(projectFinal);
                hasDownstreamProgress = true;
            }

            var presentations = (await unitOfWork.GetRepository<ProjectPresentation, int>()
                .GetAllAsync(p => p.Id == inscriptionModalityId && p.StatusRegister)).ToList();
            if (presentations.Count > 0)
            {
                activeExtensions.AddRange(presentations);
                hasDownstreamProgress = true;
            }

            // Práctica Académica
            var practice = await unitOfWork.GetRepository<AcademicPractice, int>().GetByIdAsync(inscriptionModalityId);
            if (practice != null && practice.StatusRegister)
            {
                activeExtensions.Add(practice);
                var practiceState = await stateStageRepo.GetByIdAsync(practice.IdStateStage);
                if (HasAcademicPracticeProgress(practice, practiceState))
                    hasDownstreamProgress = true;
            }

            // Modalidades menores / Emprendimiento
            var coTerminal = await unitOfWork.GetRepository<CoTerminal, int>().GetByIdAsync(inscriptionModalityId);
            if (coTerminal != null && coTerminal.StatusRegister)
            {
                activeExtensions.Add(coTerminal);
                var state = await stateStageRepo.GetByIdAsync(coTerminal.IdStateStage);
                if (HasCoTerminalProgress(coTerminal, state))
                    hasDownstreamProgress = true;
            }

            var seminar = await unitOfWork.GetRepository<Seminar, int>().GetByIdAsync(inscriptionModalityId);
            if (seminar != null && seminar.StatusRegister)
            {
                activeExtensions.Add(seminar);
                var state = await stateStageRepo.GetByIdAsync(seminar.IdStateStage);
                if (HasSeminarProgress(seminar, state))
                    hasDownstreamProgress = true;
            }

            var article = await unitOfWork.GetRepository<ScientificArticle, int>().GetByIdAsync(inscriptionModalityId);
            if (article != null && article.StatusRegister)
            {
                activeExtensions.Add(article);
                var state = await stateStageRepo.GetByIdAsync(article.IdStateStage);
                if (HasScientificArticleProgress(article, state))
                    hasDownstreamProgress = true;
            }

            var avg = await unitOfWork.GetRepository<AcademicAverage, int>().GetByIdAsync(inscriptionModalityId);
            if (avg != null && avg.StatusRegister)
            {
                activeExtensions.Add(avg);
                var state = await stateStageRepo.GetByIdAsync(avg.IdStateStage);
                if (HasAcademicAverageProgress(avg, state))
                    hasDownstreamProgress = true;
            }

            var saberPro = await unitOfWork.GetRepository<SaberPro, int>().GetByIdAsync(inscriptionModalityId);
            if (saberPro != null && saberPro.StatusRegister)
            {
                activeExtensions.Add(saberPro);
                var state = await stateStageRepo.GetByIdAsync(saberPro.IdStateStage);
                if (HasSaberProProgress(saberPro, state))
                    hasDownstreamProgress = true;
            }

            var entrepreneurship = await unitOfWork.GetRepository<Entrepreneurship, int>().GetByIdAsync(inscriptionModalityId);
            if (entrepreneurship != null && entrepreneurship.StatusRegister)
            {
                activeExtensions.Add(entrepreneurship);
                var state = await stateStageRepo.GetByIdAsync(entrepreneurship.IdStateStage);
                if (HasEntrepreneurshipProgress(entrepreneurship, state))
                    hasDownstreamProgress = true;
            }

            // Documentos activos
            var activeDocumentsCount = await unitOfWork.GetRepository<Document, int>()
                .CountAsync(d => d.IdInscriptionModality == inscriptionModalityId && d.StatusRegister, cancellationToken);

            // Asignaciones docentes activas
            var activeTeachersCount = await unitOfWork.GetRepository<TeachingAssignment, int>()
                .CountAsync(ta => ta.IdInscriptionModality == inscriptionModalityId && ta.StatusRegister && ta.RevocationDate == null, cancellationToken);

            // Evaluaciones activas vinculadas a la inscripción y sus modalidades
            var activeEvaluations = (await unitOfWork.GetRepository<Evaluation, int>()
                .GetAllAsync(e => e.EntityId == inscriptionModalityId && e.StatusRegister))
                .Where(e => ModalityEvaluationEntityTypes.Contains(e.EntityType))
                .ToList();

            var activeEvaluationsCount = activeEvaluations.Count;
            var hasDownstreamEvals = activeEvaluations.Any(e => !string.Equals(e.EntityType, nameof(InscriptionModality), StringComparison.OrdinalIgnoreCase));

            if (activeDocumentsCount > 0 || activeTeachersCount > 0 || hasDownstreamEvals)
            {
                hasDownstreamProgress = true;
            }

            // Estudiantes activos vinculados
            var activeStudentsCount = await unitOfWork.GetRepository<UserInscriptionModality, int>()
                .CountAsync(uim => uim.IdInscriptionModality == inscriptionModalityId && uim.StatusRegister, cancellationToken);

            var canDelete = blockingReasons.Count == 0;
            var eligibility = new InscriptionDeletionEligibilityDto
            {
                InscriptionModalityId = inscriptionModalityId,
                CanDelete = canDelete,
                WillRevokeModalityPermissions = canDelete && modality != null &&
                    (isApprovedOrAutoApplied || inscription.IdStageModality.HasValue) &&
                    PermissionAssignmentService.GetAllStudentPermissionsForModality(modality.Code).Length > 0,
                WillDeactivateInitialExtension = canDelete && activeExtensions.Count > 0,
                CurrentStageName = stageModality?.Name,
                HasDownstreamProgress = hasDownstreamProgress,
                ActiveDocumentsCount = activeDocumentsCount,
                ActiveTeachersCount = activeTeachersCount,
                ActiveEvaluationsCount = activeEvaluationsCount,
                ActiveStudentsCount = activeStudentsCount,
                BlockingReasons = blockingReasons
            };

            return new InscriptionDeletionEvaluation(
                eligibility,
                inscription,
                modality,
                stateInscription,
                activeExtensions);
        }

        private static bool HasAcademicPracticeProgress(AcademicPractice ap, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || !string.IsNullOrWhiteSpace(ap.Title)
            || !string.IsNullOrWhiteSpace(ap.InstitutionName)
            || !string.IsNullOrWhiteSpace(ap.InstitutionContact)
            || ap.PracticeStartDate.HasValue
            || ap.PracticeEndDate.HasValue
            || (ap.PracticeHours.HasValue && ap.PracticeHours.Value != 640)
            || !string.IsNullOrWhiteSpace(ap.Observations)
            || !string.IsNullOrWhiteSpace(ap.EvaluatorObservations)
            || ap.AvalApprovalDate.HasValue
            || ap.PlanApprovalDate.HasValue
            || ap.DevelopmentCompletionDate.HasValue
            || ap.FinalReportApprovalDate.HasValue
            || ap.FinalApprovalDate.HasValue;

        private static bool HasCoTerminalProgress(CoTerminal ct, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || !string.IsNullOrWhiteSpace(ct.PostgraduateProgramName)
            || !string.IsNullOrWhiteSpace(ct.UniversityName)
            || ct.FirstSemesterAverage.HasValue
            || !string.IsNullOrWhiteSpace(ct.Observations);

        private static bool HasSeminarProgress(Seminar s, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || !string.IsNullOrWhiteSpace(s.SeminarName)
            || s.AttendancePercentage.HasValue
            || s.FinalGrade.HasValue
            || !string.IsNullOrWhiteSpace(s.Observations);

        private static bool HasEntrepreneurshipProgress(Entrepreneurship e, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || !string.IsNullOrWhiteSpace(e.InitiativeTitle)
            || !string.IsNullOrWhiteSpace(e.EconomicSector)
            || e.PitchApprovalDate.HasValue
            || !string.IsNullOrWhiteSpace(e.Observations);

        private static bool HasScientificArticleProgress(ScientificArticle sa, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || !string.IsNullOrWhiteSpace(sa.ArticleTitle)
            || !string.IsNullOrWhiteSpace(sa.JournalName)
            || !string.IsNullOrWhiteSpace(sa.ISSN)
            || !string.IsNullOrWhiteSpace(sa.JournalCategory)
            || sa.AcceptanceDate.HasValue
            || !string.IsNullOrWhiteSpace(sa.Observations);

        private static bool HasAcademicAverageProgress(AcademicAverage aa, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || aa.CertifiedAverage.HasValue
            || aa.HasFailedSubjects.HasValue
            || !string.IsNullOrWhiteSpace(aa.Observations);

        private static bool HasSaberProProgress(SaberPro sp, StateStage? state) =>
            (state != null && !state.IsInitialState)
            || sp.ExamDate.HasValue
            || !string.IsNullOrWhiteSpace(sp.ResultQuintile)
            || sp.ResultScore.HasValue
            || !string.IsNullOrWhiteSpace(sp.Observations);
    }
}
