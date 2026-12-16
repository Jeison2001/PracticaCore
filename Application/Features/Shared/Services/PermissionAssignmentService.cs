using Domain.Common.Auth;
using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Repositories;

namespace Application.Features.Shared.Services
{
    /// <summary>
    /// Servicio de aplicación reutilizable para asignar y revocar de forma segura permisos
    /// progresivos a los usuarios vinculados a una inscripción de modalidad.
    /// </summary>
    public static class PermissionAssignmentService
    {
        private static readonly Dictionary<string, string[]> InitialStudentPermissionsByModality =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [ModalityCodes.ProyectoGrado] =
                [
                    PermissionCodes.ProyectoGrado.N1PG,
                    PermissionCodes.ProyectoGrado.N2PGP,
                    PermissionCodes.ProyectoGrado.N3PGRP,
                    PermissionCodes.ProyectoGrado.N3PGCP,
                ],
                [ModalityCodes.PracticaAcademica] =
                [
                    PermissionCodes.PracticaAcademica.N1PA,
                    PermissionCodes.PracticaAcademica.N2PAF0,
                    PermissionCodes.PracticaAcademica.N3PAF0R,
                    PermissionCodes.PracticaAcademica.N3PAF0C,
                ],
                [ModalityCodes.CoTerminal] =
                [
                    PermissionCodes.CoTerminal.N1CT,
                    PermissionCodes.CoTerminal.N2CTR,
                    PermissionCodes.CoTerminal.N2CTC,
                ],
                [ModalityCodes.SeminarioAct] =
                [
                    PermissionCodes.Seminario.N1SA,
                    PermissionCodes.Seminario.N2SAR,
                    PermissionCodes.Seminario.N2SAC,
                ],
                [ModalityCodes.PublicacionArticulo] =
                [
                    PermissionCodes.PublicacionArticulo.N1PC,
                    PermissionCodes.PublicacionArticulo.N2PCR,
                    PermissionCodes.PublicacionArticulo.N2PCC,
                ],
                [ModalityCodes.GradoPromedio] =
                [
                    PermissionCodes.GradoPromedio.N1GP,
                    PermissionCodes.GradoPromedio.N2GPES,
                    PermissionCodes.GradoPromedio.N2GPR,
                ],
                [ModalityCodes.SaberPro] =
                [
                    PermissionCodes.SaberPro.N1SP,
                    PermissionCodes.SaberPro.N2SPR,
                    PermissionCodes.SaberPro.N2SPC,
                ],
                [ModalityCodes.Emprendimiento] =
                [
                    PermissionCodes.Emprendimiento.N1EM,
                    PermissionCodes.Emprendimiento.N2EMR,
                    PermissionCodes.Emprendimiento.N2EMC,
                ],
            };

        private static readonly string[] PgStage2Permissions =
        [
            PermissionCodes.ProyectoGrado.N2PGA,
            PermissionCodes.ProyectoGrado.N3PGRA,
            PermissionCodes.ProyectoGrado.N3PGCA,
        ];

        private static readonly string[] PgStage3Permissions =
        [
            PermissionCodes.ProyectoGrado.N2PGPR,
            PermissionCodes.ProyectoGrado.N3PGRPR,
            PermissionCodes.ProyectoGrado.N3PGCPR,
        ];

        private static readonly string[] PgStage4Permissions =
        [
            PermissionCodes.ProyectoGrado.N2PGSU,
            PermissionCodes.ProyectoGrado.N3PGCSU,
        ];

        private static readonly string[] PaStage2Permissions =
        [
            PermissionCodes.PracticaAcademica.N2PAF1,
            PermissionCodes.PracticaAcademica.N3PAF1R,
            PermissionCodes.PracticaAcademica.N3PAF1C,
        ];

        private static readonly string[] PaStage3Permissions =
        [
            PermissionCodes.PracticaAcademica.N2PAF2,
            PermissionCodes.PracticaAcademica.N3PAF2R,
            PermissionCodes.PracticaAcademica.N3PAF2C,
        ];

        public static string[] GetInitialStudentPermissionsForModality(string? modalityCode)
        {
            if (string.IsNullOrWhiteSpace(modalityCode))
                return [];

            return InitialStudentPermissionsByModality.TryGetValue(modalityCode.Trim(), out var codes)
                ? codes
                : [];
        }

        /// <summary>
        /// Retorna TODOS los permisos progresivos de todas las fases de una modalidad
        /// (para revocación completa al anular una inscripción o retirar un estudiante).
        /// </summary>
        public static string[] GetAllStudentPermissionsForModality(string? modalityCode)
        {
            if (string.IsNullOrWhiteSpace(modalityCode))
                return [];

            var normalized = modalityCode.Trim();
            if (string.Equals(normalized, ModalityCodes.ProyectoGrado, StringComparison.OrdinalIgnoreCase))
            {
                return GetInitialStudentPermissionsForModality(normalized)
                    .Concat(PgStage2Permissions)
                    .Concat(PgStage3Permissions)
                    .Concat(PgStage4Permissions)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            if (string.Equals(normalized, ModalityCodes.PracticaAcademica, StringComparison.OrdinalIgnoreCase))
            {
                return GetInitialStudentPermissionsForModality(normalized)
                    .Concat(PaStage2Permissions)
                    .Concat(PaStage3Permissions)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            return GetInitialStudentPermissionsForModality(normalized);
        }

        /// <summary>
        /// Retorna los permisos progresivos acumulados hasta la fase actual de la modalidad
        /// (para sincronizar permisos al agregar un estudiante a una inscripción ya en curso).
        /// </summary>
        public static string[] GetAccumulatedStudentPermissionsUpToStage(
            string? modalityCode,
            int? stageOrder,
            string? stageCode = null)
        {
            if (string.IsNullOrWhiteSpace(modalityCode))
                return [];

            var normalized = modalityCode.Trim();
            var effectiveOrder = ResolveEffectiveStageOrder(normalized, stageOrder, stageCode);

            if (string.Equals(normalized, ModalityCodes.ProyectoGrado, StringComparison.OrdinalIgnoreCase))
            {
                var result = new List<string>(GetInitialStudentPermissionsForModality(normalized));
                if (effectiveOrder >= 2) result.AddRange(PgStage2Permissions);
                if (effectiveOrder >= 3) result.AddRange(PgStage3Permissions);
                if (effectiveOrder >= 4) result.AddRange(PgStage4Permissions);
                return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }

            if (string.Equals(normalized, ModalityCodes.PracticaAcademica, StringComparison.OrdinalIgnoreCase))
            {
                var result = new List<string>(GetInitialStudentPermissionsForModality(normalized));
                if (effectiveOrder >= 2) result.AddRange(PaStage2Permissions);
                if (effectiveOrder >= 3) result.AddRange(PaStage3Permissions);
                return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }

            return GetInitialStudentPermissionsForModality(normalized);
        }

        private static int ResolveEffectiveStageOrder(string modalityCode, int? stageOrder, string? stageCode)
        {
            if (!string.IsNullOrWhiteSpace(stageCode))
            {
                var trimmedCode = stageCode.Trim();
                if (string.Equals(modalityCode, ModalityCodes.ProyectoGrado, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(trimmedCode, StageModalityCodes.PgFaseSustentacion, StringComparison.OrdinalIgnoreCase))
                        return 4;
                    if (string.Equals(trimmedCode, StageModalityCodes.PgFaseProyectoInforme, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmedCode, StageModalityCodes.PgFaseProyecto, StringComparison.OrdinalIgnoreCase))
                        return 3;
                    if (string.Equals(trimmedCode, StageModalityCodes.PgFaseAnteproyecto, StringComparison.OrdinalIgnoreCase))
                        return 2;
                    if (string.Equals(trimmedCode, StageModalityCodes.PgFasePropuesta, StringComparison.OrdinalIgnoreCase))
                        return 1;
                }
                else if (string.Equals(modalityCode, ModalityCodes.PracticaAcademica, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(trimmedCode, StageModalityCodes.PaFaseEvaluacion, StringComparison.OrdinalIgnoreCase))
                        return 3;
                    if (string.Equals(trimmedCode, StageModalityCodes.PaFaseDesarrollo, StringComparison.OrdinalIgnoreCase))
                        return 2;
                    if (string.Equals(trimmedCode, StageModalityCodes.PaFaseInscripcion, StringComparison.OrdinalIgnoreCase))
                        return 1;
                }
            }

            return stageOrder is > 0 ? stageOrder.Value : 1;
        }

        public static async Task AssignPermissionsToInscriptionUsersAsync(
            IUnitOfWork unitOfWork,
            int inscriptionModalityId,
            string[] permissionCodes,
            int? triggeredByUserId,
            CancellationToken cancellationToken = default)
        {
            if (permissionCodes == null || permissionCodes.Length == 0) return;

            cancellationToken.ThrowIfCancellationRequested();

            var userInscriptionModalityRepo = unitOfWork.GetRepository<UserInscriptionModality, int>();

            // 1. Obtener los usuarios vinculados y confirmados en la inscripción
            var userIds = (await userInscriptionModalityRepo.GetAllAsync(
                    x => x.IdInscriptionModality == inscriptionModalityId && x.StatusRegister && x.IsConfirmed))
                .Select(x => x.IdUser)
                .Distinct()
                .ToList();

            await AssignPermissionsToUsersAsync(unitOfWork, userIds, permissionCodes, triggeredByUserId, cancellationToken);
        }

        public static async Task AssignPermissionsToUsersAsync(
            IUnitOfWork unitOfWork,
            IReadOnlyCollection<int> userIds,
            string[] permissionCodes,
            int? triggeredByUserId,
            CancellationToken cancellationToken = default)
        {
            if (userIds == null || userIds.Count == 0 || permissionCodes == null || permissionCodes.Length == 0)
                return;

            cancellationToken.ThrowIfCancellationRequested();

            var distinctUserIds = userIds.Distinct().ToList();
            var permissionRepo = unitOfWork.GetRepository<Permission, int>();
            var userPermissionRepo = unitOfWork.GetRepository<UserPermission, int>();

            // 1. Resolver permisos activos solicitados junto con sus ancestros activos
            var activePermissions = (await permissionRepo.GetAllAsync(p => p.StatusRegister)).ToList();
            var resolvedPermissions = PermissionTreeHelper.ResolveActiveWithAncestors(activePermissions, permissionCodes);
            if (resolvedPermissions.Count == 0) return;

            var resolvedPermissionIds = resolvedPermissions.Select(p => p.Id).ToList();

            // 2. Cargar en lote los UserPermission existentes para evitar consultas N+1
            var existingUserPermissions = (await userPermissionRepo.GetAllAsync(
                    up => distinctUserIds.Contains(up.IdUser) && resolvedPermissionIds.Contains(up.IdPermission)))
                .GroupBy(up => (up.IdUser, up.IdPermission))
                .ToDictionary(g => g.Key, g => g.First());

            var now = DateTimeOffset.UtcNow;
            var auditUserId = triggeredByUserId is > 0 ? triggeredByUserId : null;
            var toAdd = new List<UserPermission>();

            foreach (var userId in distinctUserIds)
            {
                foreach (var permId in resolvedPermissionIds)
                {
                    if (!existingUserPermissions.TryGetValue((userId, permId), out var existing))
                    {
                        toAdd.Add(new UserPermission
                        {
                            IdUser = userId,
                            IdPermission = permId,
                            IdUserCreatedAt = auditUserId,
                            OperationRegister = "Asignado automáticamente por DomainEvent",
                            StatusRegister = true,
                            CreatedAt = now
                        });
                    }
                    else if (!existing.StatusRegister)
                    {
                        existing.StatusRegister = true;
                        existing.UpdatedAt = now;
                        existing.IdUserUpdatedAt = auditUserId;
                        existing.OperationRegister = "Reactivado automáticamente por DomainEvent";
                        await userPermissionRepo.UpdateAsync(existing);
                    }
                }
            }

            if (toAdd.Count > 0)
            {
                await userPermissionRepo.AddRangeAsync(toAdd);
            }
        }

        /// <summary>
        /// Revoca (StatusRegister = false) TODOS los permisos progresivos de todas las fases de una modalidad
        /// para los usuarios indicados, preservando siempre cualquier permiso respaldado por un rol activo
        /// del usuario o por otra inscripción activa de la misma modalidad.
        /// </summary>
        public static async Task<int> RevokeModalityPermissionsIfUnusedAsync(
            IUnitOfWork unitOfWork,
            int excludedInscriptionModalityId,
            int modalityId,
            string modalityCode,
            IReadOnlyCollection<int> userIds,
            int? triggeredByUserId,
            CancellationToken cancellationToken = default)
        {
            if (userIds == null || userIds.Count == 0)
                return 0;

            var permissionCodes = GetAllStudentPermissionsForModality(modalityCode);
            if (permissionCodes.Length == 0)
                return 0;

            cancellationToken.ThrowIfCancellationRequested();

            var permissionRepo = unitOfWork.GetRepository<Permission, int>();
            var activePermissions = (await permissionRepo.GetAllAsync(p => p.StatusRegister)).ToList();
            var resolvedPermissions = PermissionTreeHelper.ResolveActiveWithAncestors(activePermissions, permissionCodes);
            if (resolvedPermissions.Count == 0)
                return 0;

            var candidatePermissionIds = resolvedPermissions.Select(p => p.Id).ToHashSet();
            var distinctUserIds = userIds.Distinct().ToList();

            // 1. Excluir usuarios que aún tengan otra inscripción activa (no rechazada) de esta misma modalidad
            var uimRepo = unitOfWork.GetRepository<UserInscriptionModality, int>();
            var otherLinks = (await uimRepo.GetAllAsync(
                uim => distinctUserIds.Contains(uim.IdUser)
                       && uim.IdInscriptionModality != excludedInscriptionModalityId
                       && uim.StatusRegister
                       && uim.IsConfirmed)).ToList();

            var usersWithAnotherActiveSameModality = new HashSet<int>();
            if (otherLinks.Count > 0)
            {
                var otherInscriptionIds = otherLinks.Select(x => x.IdInscriptionModality).Distinct().ToList();
                var rejectedStateIds = (await unitOfWork.GetRepository<StateInscription, int>()
                    .GetAllAsync(s => s.IsRejectionState || s.Code == StateInscriptionCodes.Rechazado))
                    .Select(s => s.Id)
                    .ToHashSet();

                var otherActiveSameModalityIds = (await unitOfWork.GetRepository<InscriptionModality, int>()
                    .GetAllAsync(im => otherInscriptionIds.Contains(im.Id)
                                       && im.IdModality == modalityId
                                       && im.StatusRegister
                                       && !im.IsFinalRejection
                                       && !rejectedStateIds.Contains(im.IdStateInscription)))
                    .Select(im => im.Id)
                    .ToHashSet();

                foreach (var link in otherLinks)
                {
                    if (otherActiveSameModalityIds.Contains(link.IdInscriptionModality))
                        usersWithAnotherActiveSameModality.Add(link.IdUser);
                }
            }

            var eligibleUserIds = distinctUserIds
                .Where(uid => !usersWithAnotherActiveSameModality.Contains(uid))
                .ToList();

            if (eligibleUserIds.Count == 0)
                return 0;

            // 2. Respaldar permisos provenientes de roles activos (UserRole -> RolePermission)
            var activeUserRoles = (await unitOfWork.GetRepository<UserRole, int>()
                .GetAllAsync(ur => eligibleUserIds.Contains(ur.IdUser) && ur.StatusRegister)).ToList();

            var activeRoleIds = activeUserRoles.Select(ur => ur.IdRole).Distinct().ToList();
            var rolePermissionsByRole = activeRoleIds.Count > 0
                ? (await unitOfWork.GetRepository<RolePermission, int>()
                    .GetAllAsync(rp => activeRoleIds.Contains(rp.IdRole) && rp.StatusRegister))
                    .GroupBy(rp => rp.IdRole)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.IdPermission).ToHashSet())
                : new Dictionary<int, HashSet<int>>();

            var protectedPermsByUser = eligibleUserIds.ToDictionary(uid => uid, _ => new HashSet<int>());
            foreach (var ur in activeUserRoles)
            {
                if (rolePermissionsByRole.TryGetValue(ur.IdRole, out var perms))
                {
                    protectedPermsByUser[ur.IdUser].UnionWith(perms);
                }
            }

            // 3. Desactivar UserPermission activos que correspondan únicamente a la modalidad anulada
            var userPermissionRepo = unitOfWork.GetRepository<UserPermission, int>();
            var activeUserPermissions = (await userPermissionRepo.GetAllAsync(
                up => eligibleUserIds.Contains(up.IdUser)
                      && candidatePermissionIds.Contains(up.IdPermission)
                      && up.StatusRegister)).ToList();

            var now = DateTimeOffset.UtcNow;
            var auditUserId = triggeredByUserId is > 0 ? triggeredByUserId : null;
            var revokedCount = 0;

            foreach (var up in activeUserPermissions)
            {
                if (protectedPermsByUser.TryGetValue(up.IdUser, out var protectedSet) &&
                    protectedSet.Contains(up.IdPermission))
                {
                    continue;
                }

                // Solo revocar permisos otorgados/reactivados automáticamente por eventos de modalidad;
                // nunca tocar permisos asignados manualmente desde Seguridad ni por sincronización de rol.
                var op = up.OperationRegister ?? string.Empty;
                var isAutoModalityGrant =
                    op.StartsWith("Asignado automáticamente por DomainEvent", StringComparison.OrdinalIgnoreCase) ||
                    op.StartsWith("Reactivado automáticamente por DomainEvent", StringComparison.OrdinalIgnoreCase);

                if (!isAutoModalityGrant)
                {
                    continue;
                }

                up.StatusRegister = false;
                up.UpdatedAt = now;
                up.IdUserUpdatedAt = auditUserId;
                up.OperationRegister = "Revocado al anular selección de modalidad";
                await userPermissionRepo.UpdateAsync(up);
                revokedCount++;
            }

            return revokedCount;
        }
    }
}

