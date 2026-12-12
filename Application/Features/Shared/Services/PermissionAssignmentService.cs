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

        public static string[] GetInitialStudentPermissionsForModality(string? modalityCode)
        {
            if (string.IsNullOrWhiteSpace(modalityCode))
                return [];

            return InitialStudentPermissionsByModality.TryGetValue(modalityCode.Trim(), out var codes)
                ? codes
                : [];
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
            var permissionRepo = unitOfWork.GetRepository<Permission, int>();
            var userPermissionRepo = unitOfWork.GetRepository<UserPermission, int>();

            // 1. Obtener los usuarios vinculados y confirmados en la inscripción
            var userIds = (await userInscriptionModalityRepo.GetAllAsync(
                    x => x.IdInscriptionModality == inscriptionModalityId && x.StatusRegister && x.IsConfirmed))
                .Select(x => x.IdUser)
                .Distinct()
                .ToList();

            if (userIds.Count == 0) return;

            // 2. Resolver permisos activos solicitados junto con sus ancestros activos
            var activePermissions = (await permissionRepo.GetAllAsync(p => p.StatusRegister)).ToList();
            var resolvedPermissions = PermissionTreeHelper.ResolveActiveWithAncestors(activePermissions, permissionCodes);
            if (resolvedPermissions.Count == 0) return;

            var resolvedPermissionIds = resolvedPermissions.Select(p => p.Id).ToList();

            // 3. Cargar en lote los UserPermission existentes para evitar consultas N+1
            var existingUserPermissions = (await userPermissionRepo.GetAllAsync(
                    up => userIds.Contains(up.IdUser) && resolvedPermissionIds.Contains(up.IdPermission)))
                .GroupBy(up => (up.IdUser, up.IdPermission))
                .ToDictionary(g => g.Key, g => g.First());

            var now = DateTimeOffset.UtcNow;
            var auditUserId = triggeredByUserId is > 0 ? triggeredByUserId : null;
            var toAdd = new List<UserPermission>();

            foreach (var userId in userIds)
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
        /// Revoca (StatusRegister = false) los permisos progresivos iniciales de una modalidad para los usuarios
        /// indicados, preservando siempre cualquier permiso respaldado por un rol activo del usuario o por otra
        /// inscripción activa de la misma modalidad.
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

            var permissionCodes = GetInitialStudentPermissionsForModality(modalityCode);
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
                var otherActiveSameModalityIds = (await unitOfWork.GetRepository<InscriptionModality, int>()
                    .GetAllAsync(im => otherInscriptionIds.Contains(im.Id)
                                       && im.IdModality == modalityId
                                       && im.StatusRegister
                                       && !im.IsFinalRejection))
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

