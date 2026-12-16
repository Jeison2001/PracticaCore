using System.Net;
using System.Net.Http.Json;
using Api.Responses;
using Application.Shared.DTOs.Users;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests.Integration.Users
{
    public class DeleteUserPermanentlyTests : IntegrationTestBase
    {
        public DeleteUserPermanentlyTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private sealed record BaseSeed(
            int IdTypeId,
            int ProgramId,
            int RoleId,
            int PermissionId,
            int ModalityId,
            int StateId,
            int PeriodId,
            int StageId,
            int DocTypeId,
            int EvalTypeId,
            int CargoTypeId);

        private async Task<BaseSeed> SeedBaseAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var idType = ctx.Set<IdentificationType>().FirstOrDefault(x => x.Code == "CC")
                ?? new IdentificationType { Code = "CC", Name = "Cedula", StatusRegister = true };
            if (idType.Id == 0) ctx.Set<IdentificationType>().Add(idType);

            var program = ctx.Set<AcademicProgram>().FirstOrDefault(x => x.Code == "ING_DEL_USR")
                ?? new AcademicProgram { Code = "ING_DEL_USR", Name = "Ingenieria Sistemas", StatusRegister = true };
            if (program.Id == 0) ctx.Set<AcademicProgram>().Add(program);

            var role = ctx.Set<Role>().FirstOrDefault(x => x.Code == "STUDENT")
                ?? new Role { Code = "STUDENT", Name = "Estudiante", StatusRegister = true };
            if (role.Id == 0) ctx.Set<Role>().Add(role);

            var perm = ctx.Set<Permission>().FirstOrDefault(x => x.Code == PermissionCodes.ModalidadesGrado.N2MGR)
                ?? new Permission { Code = PermissionCodes.ModalidadesGrado.N2MGR, Description = "N2MGR", StatusRegister = true };
            if (perm.Id == 0) ctx.Set<Permission>().Add(perm);

            var modality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.ProyectoGrado)
                ?? new Modality { Code = ModalityCodes.ProyectoGrado, Name = "Proyecto de Grado", MaxStudents = 2, StatusRegister = true };
            if (modality.Id == 0) ctx.Set<Modality>().Add(modality);

            var state = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Pendiente)
                ?? new StateInscription { Code = StateInscriptionCodes.Pendiente, Name = "Pendiente", StatusRegister = true };
            if (state.Id == 0) ctx.Set<StateInscription>().Add(state);

            var period = new AcademicPeriod
            {
                Code = "2026-2-U" + Guid.NewGuid().ToString("N")[..4],
                StartDate = DateTimeOffset.UtcNow.AddMonths(-1),
                EndDate = DateTimeOffset.UtcNow.AddMonths(3),
                StatusRegister = true
            };
            ctx.Set<AcademicPeriod>().Add(period);

            var docClass = ctx.Set<DocumentClass>().FirstOrDefault(x => x.Code == "DOC_ENTREGABLE_EST")
                ?? new DocumentClass { Code = "DOC_ENTREGABLE_EST", Name = "Entregable", StatusRegister = true };
            if (docClass.Id == 0) ctx.Set<DocumentClass>().Add(docClass);

            var evalType = ctx.Set<EvaluationType>().FirstOrDefault(x => x.Code == EvaluationTypeCodes.InscriptionModality)
                ?? new EvaluationType { Code = EvaluationTypeCodes.InscriptionModality, Name = "Eval Insc", StatusRegister = true };
            if (evalType.Id == 0) ctx.Set<EvaluationType>().Add(evalType);

            var cargoType = ctx.Set<TypeTeachingAssignment>().FirstOrDefault(x => x.Code == "DIRECTOR")
                ?? new TypeTeachingAssignment { Code = "DIRECTOR", Name = "Director", StatusRegister = true };
            if (cargoType.Id == 0) ctx.Set<TypeTeachingAssignment>().Add(cargoType);

            await ctx.SaveChangesAsync();

            var stage = new StageModality
            {
                IdModality = modality.Id,
                Code = "PG_U_" + Guid.NewGuid().ToString("N")[..4],
                Name = "Propuesta",
                StageOrder = 1,
                StatusRegister = true
            };
            ctx.Set<StageModality>().Add(stage);
            await ctx.SaveChangesAsync();

            var docType = new DocumentType
            {
                IdDocumentClass = docClass.Id,
                IdStageModality = stage.Id,
                Code = "DT_U_" + Guid.NewGuid().ToString("N")[..4],
                Name = "Formato",
                StatusRegister = true
            };
            ctx.Set<DocumentType>().Add(docType);
            await ctx.SaveChangesAsync();

            return new BaseSeed(idType.Id, program.Id, role.Id, perm.Id, modality.Id, state.Id, period.Id, stage.Id, docType.Id, evalType.Id, cargoType.Id);
        }

        private async Task<User> CreateUserAsync(BaseSeed seed, string prefix)
        {
            using var scope = _factory.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var suffix = Guid.NewGuid().ToString("N")[..6];
            var user = new User
            {
                FirstName = prefix,
                LastName = "User",
                Email = $"{prefix.ToLowerInvariant()}.{suffix}@unicesar.edu.co",
                Identification = "600" + suffix,
                IdIdentificationType = seed.IdTypeId,
                IdAcademicProgram = seed.ProgramId,
                StatusRegister = true
            };
            ctx.Set<User>().Add(user);
            await ctx.SaveChangesAsync();
            return user;
        }

        private static HttpRequestMessage CreateAuthorizedRequest(
            HttpMethod method,
            string url,
            int userId,
            string permissions)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Add("X-Test-UserId", userId.ToString());
            req.Headers.Add("X-Test-Permissions", permissions);
            return req;
        }

        [Theory]
        [InlineData(PermissionCodes.ModalidadesGrado.N2MGR)]
        [InlineData(PermissionCodes.ModalidadesGrado.N3MGPE)]
        [InlineData(PermissionCodes.ModalidadesGrado.N3MGPI)]
        [InlineData(PermissionCodes.Configuraciones.N2CFP)]
        public async Task DeleteAndEligibility_WithoutN3CFSU_ReturnsForbidden(string unauthorizedPerm)
        {
            var seed = await SeedBaseAsync();
            var user = await CreateUserAsync(seed, "NoAuth");

            using var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{user.Id}/deletion-eligibility", 1, unauthorizedPerm);
            (await _client.SendAsync(eligReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            using var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/User/{user.Id}", 1, unauthorizedPerm);
            (await _client.SendAsync(delReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task DeleteUser_CleanUserWithRolesPermissionsAndTokens_PhysicallyDeletesUserAndAuthRows()
        {
            var seed = await SeedBaseAsync();
            var user = await CreateUserAsync(seed, "Limpio");

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                ctx.Set<UserRole>().Add(new UserRole { IdUser = user.Id, IdRole = seed.RoleId, StatusRegister = true });
                ctx.Set<UserPermission>().Add(new UserPermission { IdUser = user.Id, IdPermission = seed.PermissionId, StatusRegister = true });
                ctx.Set<RefreshToken>().Add(new RefreshToken
                {
                    IdUser = user.Id,
                    Token = "tok_" + Guid.NewGuid().ToString("N"),
                    ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
                    StatusRegister = true
                });
                await ctx.SaveChangesAsync();
            }

            // 1. Elegibilidad -> canDelete: true
            using (var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{user.Id}/deletion-eligibility", 999, PermissionCodes.Configuraciones.N3CFSU))
            {
                var eligRes = await _client.SendAsync(eligReq);
                eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var eligBody = await eligRes.Content.ReadFromJsonAsync<ApiResponse<UserDeletionEligibilityDto>>();
                eligBody!.Data!.CanDelete.Should().BeTrue();
                eligBody.Data.BlockingReasons.Should().BeEmpty();
            }

            // 2. DELETE físico -> 200 OK
            using (var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/User/{user.Id}", 999, PermissionCodes.Configuraciones.N3CFSU))
            {
                var delRes = await _client.SendAsync(delReq);
                delRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var delBody = await delRes.Content.ReadFromJsonAsync<ApiResponse<DeleteUserPermanentlyResponseDto>>();
                delBody!.Data!.DeletedUserId.Should().Be(user.Id);
                delBody.Data.Email.Should().Be(user.Email);
                delBody.Data.Identification.Should().Be(user.Identification);
            }

            // 3. Verificar eliminación física en BD
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                (await ctx.Set<User>().FindAsync(user.Id)).Should().BeNull();
                ctx.Set<UserRole>().Any(x => x.IdUser == user.Id).Should().BeFalse();
                ctx.Set<UserPermission>().Any(x => x.IdUser == user.Id).Should().BeFalse();
                ctx.Set<RefreshToken>().Any(x => x.IdUser == user.Id).Should().BeFalse();
            }

            // 4. Usuario inexistente -> 404 NotFound
            using (var missingReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{user.Id}/deletion-eligibility", 999, PermissionCodes.Configuraciones.N3CFSU))
            {
                (await _client.SendAsync(missingReq)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            }
        }

        [Fact]
        public async Task DeleteUser_SelfDeletion_ReturnsBadRequest()
        {
            var seed = await SeedBaseAsync();
            var selfUser = await CreateUserAsync(seed, "SelfAdmin");

            using (var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{selfUser.Id}/deletion-eligibility", selfUser.Id, PermissionCodes.Configuraciones.N3CFSU))
            {
                var eligRes = await _client.SendAsync(eligReq);
                eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var elig = (await eligRes.Content.ReadFromJsonAsync<ApiResponse<UserDeletionEligibilityDto>>())!.Data!;
                elig.CanDelete.Should().BeFalse();
                elig.BlockingReasons.Should().Contain("No puede eliminar su propio usuario.");
            }

            using (var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/User/{selfUser.Id}", selfUser.Id, PermissionCodes.Configuraciones.N3CFSU))
            {
                (await _client.SendAsync(delReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }

        [Fact]
        public async Task DeleteUser_WithInscriptionActiveOrInactive_OrTeacherDocEvalHistory_IsBlocked()
        {
            var seed = await SeedBaseAsync();
            var userWithInactiveInsc = await CreateUserAsync(seed, "InscInact");
            var userWithTeacherAssign = await CreateUserAsync(seed, "DocHist");
            var userWithDoc = await CreateUserAsync(seed, "DocuHist");
            var userWithEval = await CreateUserAsync(seed, "EvalHist");

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.ModalityId,
                    IdStateInscription = seed.StateId,
                    IdAcademicPeriod = seed.PeriodId,
                    StatusRegister = false // incluso inactiva debe bloquear
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = im.Id,
                    IdUser = userWithInactiveInsc.Id,
                    IsConfirmed = true,
                    StatusRegister = false
                });

                ctx.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = im.Id,
                    IdTeacher = userWithTeacherAssign.Id,
                    IdTypeTeachingAssignment = seed.CargoTypeId,
                    IsConfirmed = true,
                    StatusRegister = false
                });

                ctx.Set<Document>().Add(new Document
                {
                    IdInscriptionModality = im.Id,
                    IdDocumentType = seed.DocTypeId,
                    Name = "doc.pdf",
                    OriginalFileName = "doc.pdf",
                    StoredFileName = "doc.pdf",
                    StoragePath = "files/doc.pdf",
                    MimeType = "application/pdf",
                    FileSize = 100,
                    IdUserCreatedAt = userWithDoc.Id,
                    StatusRegister = false
                });

                ctx.Set<Evaluation>().Add(new Evaluation
                {
                    EntityType = nameof(InscriptionModality),
                    EntityId = im.Id,
                    IdEvaluator = userWithEval.Id,
                    IdEvaluationType = seed.EvalTypeId,
                    Observations = "Observación histórica",
                    StatusRegister = false
                });

                await ctx.SaveChangesAsync();
            }

            foreach (var blockedUserId in new[] { userWithInactiveInsc.Id, userWithTeacherAssign.Id, userWithDoc.Id, userWithEval.Id })
            {
                using var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{blockedUserId}/deletion-eligibility", 999, PermissionCodes.Configuraciones.N3CFSU);
                var eligRes = await _client.SendAsync(eligReq);
                eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var elig = (await eligRes.Content.ReadFromJsonAsync<ApiResponse<UserDeletionEligibilityDto>>())!.Data!;
                elig.CanDelete.Should().BeFalse();
                elig.BlockingReasons.Should().NotBeEmpty();

                using var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/User/{blockedUserId}", 999, PermissionCodes.Configuraciones.N3CFSU);
                (await _client.SendAsync(delReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }

        [Fact]
        public async Task DeleteUser_ReferencedOnlyInAuditColumns_OfInscriptionOrSlaConfig_IsBlocked()
        {
            var seed = await SeedBaseAsync();
            var userInInscAudit = await CreateUserAsync(seed, "AuditInsc");
            var userInSlaAudit = await CreateUserAsync(seed, "AuditSla");

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                ctx.Set<InscriptionModality>().Add(new InscriptionModality
                {
                    IdModality = seed.ModalityId,
                    IdStateInscription = seed.StateId,
                    IdAcademicPeriod = seed.PeriodId,
                    IdUserCreatedAt = userInInscAudit.Id,
                    StatusRegister = true
                });

                ctx.Set<SlaAlertConfiguration>().Add(new SlaAlertConfiguration
                {
                    IsEnabled = true,
                    IdUserCreatedAt = userInSlaAudit.Id,
                    StatusRegister = true
                });

                await ctx.SaveChangesAsync();
            }

            foreach (var blockedUserId in new[] { userInInscAudit.Id, userInSlaAudit.Id })
            {
                using var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/{blockedUserId}/deletion-eligibility", 999, PermissionCodes.Configuraciones.N3CFSU);
                var eligRes = await _client.SendAsync(eligReq);
                eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var elig = (await eligRes.Content.ReadFromJsonAsync<ApiResponse<UserDeletionEligibilityDto>>())!.Data!;
                elig.CanDelete.Should().BeFalse();
                elig.BlockingReasons.Should().Contain(r => r.Contains("autor o editor"));

                using var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/User/{blockedUserId}", 999, PermissionCodes.Configuraciones.N3CFSU);
                (await _client.SendAsync(delReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }
    }
}
