using Domain.Entities;
using Domain.Interfaces.Common;

namespace Application.Common.Services.Jobs
{
    public interface INotificationBackgroundJob : ITransientService
    {
        Task HandleEntityCreationAsync<T, TId>(TId id) where T : BaseEntity<TId> where TId : struct;
        Task HandleProposalCreationAsync(int proposalId);
        Task HandleProposalChangeAsync(int proposalId, int oldStateId);
        Task HandleTeachingAssignmentCreationAsync(int assignmentId);
        Task HandleTeachingAssignmentChangeAsync(int assignmentId, int oldTeacherId);
        Task HandleAcademicPracticeChangeAsync(int practiceId, int oldStateId);
        Task HandlePreliminaryProjectChangeAsync(int preliminaryId, int oldStateId);
        Task HandleProjectFinalChangeAsync(int projectFinalId, int oldStateId);
        Task HandleProjectPresentationChangeAsync(int presentationId, int oldStateId);
        Task HandleInscriptionCreationAsync(int inscriptionId);
        Task HandleInscriptionChangeAsync(int inscriptionId, int oldStateId);
        Task HandleUserInscriptionInvitationAsync(int userInscriptionModalityId);
        Task HandleCoTerminalChangeAsync(int entityId, int oldStateId);
        Task HandleSeminarChangeAsync(int entityId, int oldStateId);
        Task HandleSaberProChangeAsync(int entityId, int oldStateId);
        Task HandleScientificArticleChangeAsync(int entityId, int oldStateId);
        Task HandleEntrepreneurshipChangeAsync(int entityId, int oldStateId);
        Task HandleAdvisorObservationAddedAsync(int evaluationId);
        Task HandleAcademicAverageChangeAsync(int entityId, int oldStateId);
        Task HandleUserCreationAsync(int userId);
    }
}
