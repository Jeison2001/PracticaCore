using Application.Common.Helpers;
using Domain.Entities;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services.Notifications;
using Domain.Interfaces.Services.Notifications.Handlers;
using Microsoft.Extensions.Logging;

namespace Application.Common.Services.Notifications.Handlers
{
    /// <summary>
    /// Handler específico para invitaciones posteriores de co-estudiantes (UserInscriptionModality).
    /// Encola únicamente INSCRIPTION_COSTUDENT_INVITED para el compañero agregado en la edición única,
    /// sin reenviar INSCRIPTION_CREATED ni duplicar invitaciones previas.
    /// </summary>
    public class UserInscriptionModalityChangeHandler : IEntityChangeHandler<UserInscriptionModality, int>
    {
        private readonly IEmailNotificationQueueService _queueService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<UserInscriptionModalityChangeHandler> _logger;

        public UserInscriptionModalityChangeHandler(
            IEmailNotificationQueueService queueService,
            IUnitOfWork unitOfWork,
            ILogger<UserInscriptionModalityChangeHandler> logger)
        {
            _queueService = queueService;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        public Task HandleChangeAsync(UserInscriptionModality oldEntity, UserInscriptionModality newEntity, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public async Task HandleCreationAsync(UserInscriptionModality entity, CancellationToken cancellationToken = default)
        {
            if (!entity.StatusRegister || entity.IsConfirmed)
                return;

            var inscription = await _unitOfWork.GetRepository<InscriptionModality, int>()
                .GetByIdAsync(entity.IdInscriptionModality);
            if (inscription == null || !inscription.StatusRegister)
                return;

            var invitedUser = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(entity.IdUser);
            if (invitedUser == null || string.IsNullOrWhiteSpace(invitedUser.Email))
            {
                _logger.LogWarning(
                    "No se encontró usuario/correo para co-estudiante invitado UserId={UserId} en InscriptionId={InscriptionId}",
                    entity.IdUser,
                    inscription.Id);
                return;
            }

            var inviterId = entity.IdUserUpdatedAt is > 0
                ? entity.IdUserUpdatedAt
                : (entity.IdUserCreatedAt is > 0 ? entity.IdUserCreatedAt : inscription.IdUserCreatedAt);

            User? inviter = null;
            if (inviterId.HasValue)
            {
                inviter = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(inviterId.Value);
            }
            if (inviter == null)
            {
                var confirmedLink = await _unitOfWork.GetRepository<UserInscriptionModality, int>()
                    .GetFirstOrDefaultAsync(
                        x => x.IdInscriptionModality == inscription.Id && x.StatusRegister && x.IsConfirmed,
                        cancellationToken);
                if (confirmedLink != null)
                {
                    inviter = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(confirmedLink.IdUser);
                }
            }

            var modality = inscription.IdModality > 0
                ? await _unitOfWork.GetRepository<Modality, int>().GetByIdAsync(inscription.IdModality)
                : null;
            var academicPeriod = inscription.IdAcademicPeriod > 0
                ? await _unitOfWork.GetRepository<AcademicPeriod, int>().GetByIdAsync(inscription.IdAcademicPeriod)
                : null;

            var inviterName = inviter != null ? $"{inviter.FirstName} {inviter.LastName}".Trim() : string.Empty;
            var inviterEmail = inviter?.Email ?? string.Empty;
            var inscriptionDate = NotificationFormattingHelper.ToColombiaDate(
                inscription.CreatedAt != default ? inscription.CreatedAt : DateTimeOffset.UtcNow);

            var invitedEventData = new Dictionary<string, object>
            {
                ["InscriptionId"] = inscription.Id,
                ["InscriptionModalityId"] = inscription.Id,
                ["ModalityName"] = modality?.Name ?? string.Empty,
                ["AcademicPeriod"] = academicPeriod?.Code ?? string.Empty,
                ["AcademicPeriodCode"] = academicPeriod?.Code ?? string.Empty,
                ["InscriptionDate"] = inscriptionDate,
                ["CreatorName"] = inviterName,
                ["CreatorEmail"] = inviterEmail,
                ["InvitedStudentName"] = $"{invitedUser.FirstName} {invitedUser.LastName}".Trim(),
                ["InvitedStudentEmail"] = invitedUser.Email,
                ["TopAccentColor"] = NotificationFormattingHelper.GetTopAccentColor("info")
            };

            var inviteJobId = _queueService.EnqueueEventNotification("INSCRIPTION_COSTUDENT_INVITED", invitedEventData);
            _logger.LogInformation(
                "Notificación INSCRIPTION_COSTUDENT_INVITED encolada por adición posterior - Inscription ID: {InscriptionId}, UserId: {UserId}, JobId: {JobId}",
                inscription.Id,
                invitedUser.Id,
                inviteJobId);
        }
    }
}
