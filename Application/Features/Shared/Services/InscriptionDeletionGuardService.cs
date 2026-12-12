using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Repositories;

namespace Application.Features.Shared.Services
{
    /// <summary>
    /// Resultado interno de evaluación de elegibilidad para borrado lógico de una inscripción de modalidad.
    /// </summary>
    public sealed record InscriptionDeletionEvaluation(
        InscriptionDeletionEligibilityDto Eligibility,
        InscriptionModality Inscription,
        Modality? Modality,
        StateInscription? StateInscription,
        BaseEntity<int>? InitialExtensionEntity,
        string? InitialExtensionEntityName);

    /// <summary>
    /// Centraliza las reglas de negocio que determinan cuándo una inscripción de selección de modalidad
    /// puede ser eliminada (borrado lógico controlado) y cuándo debe bloquearse por avance posterior.
    /// </summary>
    public static class InscriptionDeletionGuardService
    {
        public static async Task<InscriptionDeletionEvaluation> EvaluateAsync(
            IUnitOfWork unitOfWork,
            int inscriptionModalityId,
            CancellationToken cancellationToken = default)
        {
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
            BaseEntity<int>? initialExtensionEntity = null;
            string? initialExtensionEntityName = null;

            // 1. Ya inactiva / eliminada
            if (!inscription.StatusRegister)
            {
                blockingReasons.Add("Esta inscripción ya se encuentra eliminada/inactiva.");
            }

            var stateCode = stateInscription?.Code;
            var isApprovedOrAutoApplied =
                string.Equals(stateCode, StateInscriptionCodes.Aprobado, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(stateCode, StateInscriptionCodes.NoAplica, StringComparison.OrdinalIgnoreCase);

            // Nota: Los períodos académicos cerrados o anteriores quedan a criterio del administrador
            // siempre que la inscripción no registre avance real, documentos, docentes ni evaluaciones posteriores.

            // 2. Avance a fase 2 o superior
            if (stageModality != null && stageModality.StageOrder > 1)
            {
                blockingReasons.Add(
                    $"La inscripción ya avanzó a una fase posterior ('{stageModality.Name}', fase {stageModality.StageOrder}).");
            }

            // 4. Proyecto de Grado: cualquiera de las 4 fases radicadas bloquea (no se crean automáticamente al aprobar)
            if (await unitOfWork.GetRepository<Proposal, int>().AnyAsync(x => x.Id == inscriptionModalityId && x.StatusRegister, cancellationToken))
                blockingReasons.Add("Ya existe una Propuesta de Proyecto de Grado radicada para esta inscripción.");

            if (await unitOfWork.GetRepository<PreliminaryProject, int>().AnyAsync(x => x.Id == inscriptionModalityId && x.StatusRegister, cancellationToken))
                blockingReasons.Add("Ya existe un Anteproyecto registrado para esta inscripción.");

            if (await unitOfWork.GetRepository<ProjectFinal, int>().AnyAsync(x => x.Id == inscriptionModalityId && x.StatusRegister, cancellationToken))
                blockingReasons.Add("Ya existe un Proyecto Final registrado para esta inscripción.");

            if (await unitOfWork.GetRepository<ProjectPresentation, int>().AnyAsync(x => x.Id == inscriptionModalityId && x.StatusRegister, cancellationToken))
                blockingReasons.Add("Ya existe una Sustentación registrada para esta inscripción.");

            var stateStageRepo = unitOfWork.GetRepository<StateStage, int>();

            // 5. Práctica Académica: el esqueleto se crea automáticamente al aprobar; bloquear solo si ya tuvo avance real
            var practice = await unitOfWork.GetRepository<AcademicPractice, int>().GetByIdAsync(inscriptionModalityId);
            if (practice != null && practice.StatusRegister)
            {
                var practiceState = await stateStageRepo.GetByIdAsync(practice.IdStateStage);
                if (HasAcademicPracticeProgress(practice, practiceState))
                {
                    blockingReasons.Add(
                        "La Práctica Académica ya registra avance o información diligenciada en su fase inicial/posterior.");
                }
                else
                {
                    initialExtensionEntity = practice;
                    initialExtensionEntityName = nameof(AcademicPractice);
                }
            }

            // 6. Modalidades menores: sus esqueletos iniciales se crean automáticamente al aprobar/NO_APLICA; bloquear si ya hubo avance real
            var coTerminal = await unitOfWork.GetRepository<CoTerminal, int>().GetByIdAsync(inscriptionModalityId);
            if (coTerminal != null && coTerminal.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(coTerminal.IdStateStage);
                if (HasCoTerminalProgress(coTerminal, state))
                {
                    blockingReasons.Add("La modalidad Co-Terminal ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = coTerminal;
                    initialExtensionEntityName = nameof(CoTerminal);
                }
            }

            var seminar = await unitOfWork.GetRepository<Seminar, int>().GetByIdAsync(inscriptionModalityId);
            if (seminar != null && seminar.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(seminar.IdStateStage);
                if (HasSeminarProgress(seminar, state))
                {
                    blockingReasons.Add("La modalidad Seminario ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = seminar;
                    initialExtensionEntityName = nameof(Seminar);
                }
            }

            var article = await unitOfWork.GetRepository<ScientificArticle, int>().GetByIdAsync(inscriptionModalityId);
            if (article != null && article.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(article.IdStateStage);
                if (HasScientificArticleProgress(article, state))
                {
                    blockingReasons.Add("La modalidad Publicación de Artículo ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = article;
                    initialExtensionEntityName = nameof(ScientificArticle);
                }
            }

            var avg = await unitOfWork.GetRepository<AcademicAverage, int>().GetByIdAsync(inscriptionModalityId);
            if (avg != null && avg.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(avg.IdStateStage);
                if (HasAcademicAverageProgress(avg, state))
                {
                    blockingReasons.Add("La modalidad Grado por Promedio ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = avg;
                    initialExtensionEntityName = nameof(AcademicAverage);
                }
            }

            var saberPro = await unitOfWork.GetRepository<SaberPro, int>().GetByIdAsync(inscriptionModalityId);
            if (saberPro != null && saberPro.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(saberPro.IdStateStage);
                if (HasSaberProProgress(saberPro, state))
                {
                    blockingReasons.Add("La modalidad Saber Pro ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = saberPro;
                    initialExtensionEntityName = nameof(SaberPro);
                }
            }

            var entrepreneurship = await unitOfWork.GetRepository<Entrepreneurship, int>().GetByIdAsync(inscriptionModalityId);
            if (entrepreneurship != null && entrepreneurship.StatusRegister)
            {
                var state = await stateStageRepo.GetByIdAsync(entrepreneurship.IdStateStage);
                if (HasEntrepreneurshipProgress(entrepreneurship, state))
                {
                    blockingReasons.Add("La modalidad Emprendimiento ya registra avance o información diligenciada.");
                }
                else
                {
                    initialExtensionEntity = entrepreneurship;
                    initialExtensionEntityName = nameof(Entrepreneurship);
                }
            }

            // 7. Documentos activos cargados
            var activeDocs = (await unitOfWork.GetRepository<Document, int>()
                .GetAllAsync(d => d.IdInscriptionModality == inscriptionModalityId && d.StatusRegister)).ToList();
            if (activeDocs.Count > 0)
            {
                blockingReasons.Add(
                    activeDocs.Count == 1
                        ? "Existe 1 documento activo cargado asociado a esta inscripción."
                        : $"Existen {activeDocs.Count} documentos activos cargados asociados a esta inscripción.");
            }

            // 8. Asignaciones docentes activas (no revocadas)
            var activeTeachers = (await unitOfWork.GetRepository<TeachingAssignment, int>()
                .GetAllAsync(ta => ta.IdInscriptionModality == inscriptionModalityId && ta.StatusRegister && ta.RevocationDate == null)).ToList();
            if (activeTeachers.Count > 0)
            {
                blockingReasons.Add(
                    activeTeachers.Count == 1
                        ? "Existe 1 asignación docente activa (director, jurado o asesor) vinculada a esta inscripción."
                        : $"Existen {activeTeachers.Count} asignaciones docentes activas vinculadas a esta inscripción.");
            }

            // 9. Evaluaciones/observaciones activas en fases posteriores (excluye las observaciones propias de InscriptionModality)
            var downstreamEvals = (await unitOfWork.GetRepository<Evaluation, int>()
                .GetAllAsync(e => e.EntityId == inscriptionModalityId
                                  && e.StatusRegister
                                  && e.EntityType != nameof(InscriptionModality))).ToList();
            if (downstreamEvals.Count > 0)
            {
                blockingReasons.Add(
                    "Ya existen evaluaciones o historial de revisión registrados en fases posteriores de la modalidad.");
            }

            var canDelete = blockingReasons.Count == 0;
            var eligibility = new InscriptionDeletionEligibilityDto
            {
                InscriptionModalityId = inscriptionModalityId,
                CanDelete = canDelete,
                WillRevokeModalityPermissions = canDelete && isApprovedOrAutoApplied && modality != null &&
                    PermissionAssignmentService.GetInitialStudentPermissionsForModality(modality.Code).Length > 0,
                WillDeactivateInitialExtension = canDelete && initialExtensionEntity != null,
                BlockingReasons = blockingReasons
            };

            return new InscriptionDeletionEvaluation(
                eligibility,
                inscription,
                modality,
                stateInscription,
                initialExtensionEntity,
                initialExtensionEntityName);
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
            || !string.IsNullOrWhiteSpace(e.MethodologicalAdvisorName)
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
