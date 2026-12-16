using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Responses;
using Application.Shared.DTOs.InscriptionModalities;
using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests.Integration.Inscription
{
    public class DeleteInscriptionModalityTests : IntegrationTestBase
    {
        public DeleteInscriptionModalityTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private sealed record SeededGraph(
            int StudentId,
            string StudentIdentification,
            int IdTypeId,
            int ProgramId,
            int ActivePeriodId,
            int ClosedPeriodId,
            int PgModalityId,
            int PaModalityId,
            int SpModalityId,
            int PendingStateId,
            int ApprovedStateId,
            int RejectedStateId,
            int NoAplicaStateId,
            int PgStage1Id,
            int PgStage2Id,
            int PaStage1Id,
            int SpStage1Id,
            int PaInitialStateStageId,
            int PaAdvancedStateStageId,
            int SpInitialStateStageId,
            int SpAdvancedStateStageId,
            int DocTypeId,
            int TeacherId,
            int TeacherTypeId,
            int StudentRoleId,
            int EvalTypeInscriptionId,
            int EvalTypeProposalId);

        private async Task<SeededGraph> SeedBaseGraphAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var idType = ctx.Set<IdentificationType>().FirstOrDefault(x => x.Code == "CC")
                ?? new IdentificationType { Code = "CC", Name = "Cedula", StatusRegister = true };
            if (idType.Id == 0) ctx.Set<IdentificationType>().Add(idType);

            var program = ctx.Set<AcademicProgram>().FirstOrDefault(x => x.Code == "ING_SIS_DEL")
                ?? new AcademicProgram { Code = "ING_SIS_DEL", Name = "Ingenieria Sistemas", StatusRegister = true };
            if (program.Id == 0) ctx.Set<AcademicProgram>().Add(program);

            var studentRole = ctx.Set<Role>().FirstOrDefault(x => x.Code == "STUDENT")
                ?? new Role { Code = "STUDENT", Name = "Estudiante", StatusRegister = true };
            if (studentRole.Id == 0) ctx.Set<Role>().Add(studentRole);

            var activePeriod = new AcademicPeriod
            {
                Code = "2026-2-" + Guid.NewGuid().ToString("N")[..4],
                StartDate = DateTimeOffset.UtcNow.AddMonths(-2),
                EndDate = DateTimeOffset.UtcNow.AddMonths(3),
                StatusRegister = true
            };
            var closedPeriod = new AcademicPeriod
            {
                Code = "2026-1-" + Guid.NewGuid().ToString("N")[..4],
                StartDate = DateTimeOffset.UtcNow.AddMonths(-10),
                EndDate = DateTimeOffset.UtcNow.AddMonths(-4),
                StatusRegister = true
            };
            ctx.Set<AcademicPeriod>().AddRange(activePeriod, closedPeriod);

            var pgModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.ProyectoGrado)
                ?? new Modality { Code = ModalityCodes.ProyectoGrado, Name = "Proyecto de Grado", RequiresApproval = true, MaxStudents = 2, StatusRegister = true };
            if (pgModality.Id == 0) ctx.Set<Modality>().Add(pgModality);

            var paModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.PracticaAcademica)
                ?? new Modality { Code = ModalityCodes.PracticaAcademica, Name = "Practica Academica", RequiresApproval = true, MaxStudents = 1, StatusRegister = true };
            if (paModality.Id == 0) ctx.Set<Modality>().Add(paModality);

            var spModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.SaberPro)
                ?? new Modality { Code = ModalityCodes.SaberPro, Name = "Saber Pro", RequiresApproval = false, MaxStudents = 1, StatusRegister = true };
            if (spModality.Id == 0) ctx.Set<Modality>().Add(spModality);

            var pendingState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Pendiente)
                ?? new StateInscription { Code = StateInscriptionCodes.Pendiente, Name = "Pendiente", IsInitialState = true, IsFinalStateForStage = false, IsRejectionState = false, StatusRegister = true };
            if (pendingState.Id == 0) ctx.Set<StateInscription>().Add(pendingState);

            var approvedState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Aprobado)
                ?? new StateInscription { Code = StateInscriptionCodes.Aprobado, Name = "Aprobada", IsInitialState = false, IsFinalStateForStage = true, IsRejectionState = false, StatusRegister = true };
            if (approvedState.Id == 0) ctx.Set<StateInscription>().Add(approvedState);

            var rejectedState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Rechazado)
                ?? new StateInscription { Code = StateInscriptionCodes.Rechazado, Name = "Rechazada", IsInitialState = false, IsFinalStateForStage = true, IsRejectionState = true, StatusRegister = true };
            if (rejectedState.Id == 0) ctx.Set<StateInscription>().Add(rejectedState);

            var noAplicaState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.NoAplica)
                ?? new StateInscription { Code = StateInscriptionCodes.NoAplica, Name = "No Aplica", IsInitialState = true, IsFinalStateForStage = true, IsRejectionState = false, StatusRegister = true };
            if (noAplicaState.Id == 0) ctx.Set<StateInscription>().Add(noAplicaState);

            var evalTypeInsc = ctx.Set<EvaluationType>().FirstOrDefault(x => x.Code == EvaluationTypeCodes.InscriptionModality)
                ?? new EvaluationType { Code = EvaluationTypeCodes.InscriptionModality, Name = "Evaluacion Inscripcion", StatusRegister = true };
            if (evalTypeInsc.Id == 0) ctx.Set<EvaluationType>().Add(evalTypeInsc);

            var evalTypeProp = ctx.Set<EvaluationType>().FirstOrDefault(x => x.Code == EvaluationTypeCodes.Proposal)
                ?? new EvaluationType { Code = EvaluationTypeCodes.Proposal, Name = "Evaluacion Propuesta", StatusRegister = true };
            if (evalTypeProp.Id == 0) ctx.Set<EvaluationType>().Add(evalTypeProp);

            var docClass = ctx.Set<DocumentClass>().FirstOrDefault(x => x.Code == "DOC_ENTREGABLE_EST")
                ?? new DocumentClass { Code = "DOC_ENTREGABLE_EST", Name = "Entregable", StatusRegister = true };
            if (docClass.Id == 0) ctx.Set<DocumentClass>().Add(docClass);

            var teacherType = ctx.Set<TypeTeachingAssignment>().FirstOrDefault(x => x.Code == "DIRECTOR")
                ?? new TypeTeachingAssignment { Code = "DIRECTOR", Name = "Director", StatusRegister = true };
            if (teacherType.Id == 0) ctx.Set<TypeTeachingAssignment>().Add(teacherType);

            await ctx.SaveChangesAsync();

            var pgStage1 = new StageModality { IdModality = pgModality.Id, Code = "PG_S1_" + Guid.NewGuid().ToString("N")[..4], Name = "Fase Propuesta", StageOrder = 1, StatusRegister = true };
            var pgStage2 = new StageModality { IdModality = pgModality.Id, Code = "PG_S2_" + Guid.NewGuid().ToString("N")[..4], Name = "Fase Anteproyecto", StageOrder = 2, StatusRegister = true };
            var paStage1 = new StageModality { IdModality = paModality.Id, Code = "PA_S1_" + Guid.NewGuid().ToString("N")[..4], Name = "Fase 0 Practica", StageOrder = 1, StatusRegister = true };
            var spStage1 = new StageModality { IdModality = spModality.Id, Code = "SP_S1_" + Guid.NewGuid().ToString("N")[..4], Name = "Fase Saber Pro", StageOrder = 1, StatusRegister = true };
            ctx.Set<StageModality>().AddRange(pgStage1, pgStage2, paStage1, spStage1);
            await ctx.SaveChangesAsync();

            var paInit = new StateStage { IdStageModality = paStage1.Id, Code = "PA_INIT_" + Guid.NewGuid().ToString("N")[..4], Name = "Pendiente Docs", IsInitialState = true, StatusRegister = true };
            var paAdv = new StateStage { IdStageModality = paStage1.Id, Code = "PA_ADV_" + Guid.NewGuid().ToString("N")[..4], Name = "En Revision", IsInitialState = false, StatusRegister = true };
            var spInit = new StateStage { IdStageModality = spStage1.Id, Code = "SP_INIT_" + Guid.NewGuid().ToString("N")[..4], Name = "Pendiente SP", IsInitialState = true, StatusRegister = true };
            var spAdv = new StateStage { IdStageModality = spStage1.Id, Code = "SP_ADV_" + Guid.NewGuid().ToString("N")[..4], Name = "Aprobado SP", IsInitialState = false, StatusRegister = true };
            ctx.Set<StateStage>().AddRange(paInit, paAdv, spInit, spAdv);

            var docType = new DocumentType
            {
                IdDocumentClass = docClass.Id,
                IdStageModality = pgStage1.Id,
                Code = "DOC_DEL_" + Guid.NewGuid().ToString("N")[..4],
                Name = "Formato Propuesta",
                StatusRegister = true
            };
            ctx.Set<DocumentType>().Add(docType);

            var uniqueSuffix = Guid.NewGuid().ToString("N")[..6];
            var studentIdent = "900" + uniqueSuffix;
            var student = new User
            {
                FirstName = "Ana",
                LastName = "Estudiante",
                Email = $"ana.{uniqueSuffix}@unicesar.edu.co",
                Identification = studentIdent,
                IdIdentificationType = idType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            var teacher = new User
            {
                FirstName = "Carlos",
                LastName = "Docente",
                Email = $"carlos.{uniqueSuffix}@unicesar.edu.co",
                Identification = "800" + uniqueSuffix,
                IdIdentificationType = idType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            ctx.Set<User>().AddRange(student, teacher);
            await ctx.SaveChangesAsync();

            ctx.Set<UserRole>().Add(new UserRole { IdUser = student.Id, IdRole = studentRole.Id, StatusRegister = true });

            // Asegurar permisos progresivos PG, PA, SP y base STUDENT
            EnsurePermissions(ctx,
                PermissionCodes.ModalidadesGrado.N1MG,
                PermissionCodes.ModalidadesGrado.N2MGR,
                PermissionCodes.ModalidadesGrado.N2MGC,
                PermissionCodes.ProyectoGrado.N1PG,
                PermissionCodes.ProyectoGrado.N2PGP,
                PermissionCodes.ProyectoGrado.N3PGRP,
                PermissionCodes.ProyectoGrado.N3PGCP,
                PermissionCodes.PracticaAcademica.N1PA,
                PermissionCodes.PracticaAcademica.N2PAF0,
                PermissionCodes.PracticaAcademica.N3PAF0R,
                PermissionCodes.PracticaAcademica.N3PAF0C,
                PermissionCodes.SaberPro.N1SP,
                PermissionCodes.SaberPro.N2SPR,
                PermissionCodes.SaberPro.N2SPC);

            await ctx.SaveChangesAsync();

            // Vincular permiso base N2MGR al rol STUDENT para comprobar que NO se revoca
            var n2mgr = ctx.Set<Permission>().First(p => p.Code == PermissionCodes.ModalidadesGrado.N2MGR);
            if (!ctx.Set<RolePermission>().Any(rp => rp.IdRole == studentRole.Id && rp.IdPermission == n2mgr.Id))
            {
                ctx.Set<RolePermission>().Add(new RolePermission { IdRole = studentRole.Id, IdPermission = n2mgr.Id, StatusRegister = true });
                await ctx.SaveChangesAsync();
            }

            return new SeededGraph(
                student.Id,
                studentIdent,
                idType.Id,
                program.Id,
                activePeriod.Id,
                closedPeriod.Id,
                pgModality.Id,
                paModality.Id,
                spModality.Id,
                pendingState.Id,
                approvedState.Id,
                rejectedState.Id,
                noAplicaState.Id,
                pgStage1.Id,
                pgStage2.Id,
                paStage1.Id,
                spStage1.Id,
                paInit.Id,
                paAdv.Id,
                spInit.Id,
                spAdv.Id,
                docType.Id,
                teacher.Id,
                teacherType.Id,
                studentRole.Id,
                evalTypeInsc.Id,
                evalTypeProp.Id);
        }

        private static void EnsurePermissions(AppDbContext ctx, params string[] codes)
        {
            var existing = ctx.Set<Permission>().Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var code in codes)
            {
                if (!existing.Contains(code))
                {
                    ctx.Set<Permission>().Add(new Permission { Code = code, Description = code, StatusRegister = true });
                }
            }
        }

        private static HttpRequestMessage CreateAuthorizedRequest(
            HttpMethod method,
            string url,
            int userId,
            string permissions,
            object? body = null)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Add("X-Test-UserId", userId.ToString());
            req.Headers.Add("X-Test-Permissions", permissions);
            if (body != null)
            {
                req.Content = new StringContent(
                    JsonSerializer.Serialize(body),
                    Encoding.UTF8,
                    "application/json");
            }
            return req;
        }

        [Theory]
        [InlineData(PermissionCodes.ModalidadesGrado.N2MGR)]
        [InlineData(PermissionCodes.ModalidadesGrado.N3MGPG)]
        [InlineData(PermissionCodes.ModalidadesGrado.N3MGPR)]
        [InlineData(PermissionCodes.Configuraciones.N3CFSU)]
        [InlineData(PermissionCodes.ProyectoGrado.N4PGPPR)]
        public async Task DeleteAndEligibility_WithoutDeletePermission_ReturnsForbidden(string unauthorizedPermission)
        {
            var seed = await SeedBaseGraphAsync();
            int inscriptionId;
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.PendingStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;
            }

            using var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/Inscription/{inscriptionId}/deletion-eligibility", 500, unauthorizedPermission);
            var eligRes = await _client.SendAsync(eligReq);
            eligRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

            using var delReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{inscriptionId}", 500, unauthorizedPermission, new DeleteInscriptionModalityDto { Reason = "Prueba no autorizada" });
            var delRes = await _client.SendAsync(delReq);
            delRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task DeleteInscription_ApprovedPgWithoutProposal_SoftDeletesRevokesModalityPermissionsAndAllowsReInscription()
        {
            var seed = await SeedBaseGraphAsync();
            int inscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PgStage1Id,
                    ApprovalDate = DateTimeOffset.UtcNow,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = seed.StudentId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                // Observacion previa de InscriptionModality NO debe bloquear
                ctx.Set<Evaluation>().Add(new Evaluation
                {
                    EntityType = nameof(InscriptionModality),
                    EntityId = inscriptionId,
                    IdEvaluator = 999,
                    IdEvaluationType = seed.EvalTypeInscriptionId,
                    Result = "APROBADO",
                    Observations = "Aprobada inicialmente",
                    StatusRegister = true
                });

                // Permisos progresivos PG + permiso base de rol N2MGR
                var permsToGrant = ctx.Set<Permission>().Where(p =>
                    p.Code == PermissionCodes.ModalidadesGrado.N2MGR ||
                    p.Code == PermissionCodes.ProyectoGrado.N1PG ||
                    p.Code == PermissionCodes.ProyectoGrado.N2PGP ||
                    p.Code == PermissionCodes.ProyectoGrado.N3PGRP ||
                    p.Code == PermissionCodes.ProyectoGrado.N3PGCP).ToList();

                foreach (var p in permsToGrant)
                {
                    ctx.Set<UserPermission>().Add(new UserPermission
                    {
                        IdUser = seed.StudentId,
                        IdPermission = p.Id,
                        StatusRegister = true,
                        OperationRegister = "Asignado automáticamente por DomainEvent"
                    });
                }

                await ctx.SaveChangesAsync();
            }

            // 1. Verificar elegibilidad
            using var eligReq = CreateAuthorizedRequest(
                HttpMethod.Get,
                $"/api/Inscription/{inscriptionId}/deletion-eligibility",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE);
            var eligRes = await _client.SendAsync(eligReq);
            eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var eligBody = await eligRes.Content.ReadFromJsonAsync<ApiResponse<InscriptionDeletionEligibilityDto>>();
            eligBody!.Data!.CanDelete.Should().BeTrue();
            eligBody.Data.WillRevokeModalityPermissions.Should().BeTrue();
            eligBody.Data.WillDeactivateInitialExtension.Should().BeFalse();

            // 2. Motivo demasiado corto -> 400
            using var badReq = CreateAuthorizedRequest(
                HttpMethod.Delete,
                $"/api/Inscription/{inscriptionId}",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE,
                new DeleteInscriptionModalityDto { Reason = "abc" });
            var badRes = await _client.SendAsync(badReq);
            badRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 3. Ejecutar borrado lógico válido
            using var delReq = CreateAuthorizedRequest(
                HttpMethod.Delete,
                $"/api/Inscription/{inscriptionId}",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE,
                new DeleteInscriptionModalityDto { Reason = "Estudiante seleccionó modalidad equivocada antes de radicar propuesta" });
            var delRes = await _client.SendAsync(delReq);
            delRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var delBody = await delRes.Content.ReadFromJsonAsync<ApiResponse<DeleteInscriptionModalityResponseDto>>();
            delBody!.Success.Should().BeTrue();
            delBody.Data!.DeactivatedStudentLinksCount.Should().Be(1);
            delBody.Data.RevokedModalityPermissionsCount.Should().Be(4);

            // 4. Verificar BD: inscripción inactiva, vínculo marcado ANULADO_POR_INSCRIPCION, PG revocados, N2MGR intacto
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = await ctx.Set<InscriptionModality>().FindAsync(inscriptionId);
                im!.StatusRegister.Should().BeFalse();
                im.OperationRegister.Should().StartWith("ANULADO_ADMIN:");

                var uim = ctx.Set<UserInscriptionModality>().Single(x => x.IdInscriptionModality == inscriptionId);
                uim.StatusRegister.Should().BeFalse();
                uim.OperationRegister.Should().Be("ANULADO_POR_INSCRIPCION");

                var activeStudentPermCodes = (from up in ctx.Set<UserPermission>()
                                              join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                                              where up.IdUser == seed.StudentId && up.StatusRegister
                                              select p.Code).ToList();
                activeStudentPermCodes.Should().Contain(PermissionCodes.ModalidadesGrado.N2MGR);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N1PG);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N3PGRP);

                ctx.Set<Evaluation>().Any(e =>
                    e.EntityType == nameof(InscriptionModality) &&
                    e.EntityId == inscriptionId &&
                    e.Result == "ANULADO").Should().BeTrue();
            }

            // 5. Patch sobre inscripción eliminada debe ser bloqueado (400)
            using var patchReq = CreateAuthorizedRequest(
                HttpMethod.Patch,
                $"/api/InscriptionModality/{inscriptionId}",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPR,
                new InscriptionModalityPatchDto { IdStateInscription = seed.RejectedStateId, Observations = "Intento tardío" });
            var patchRes = await _client.SendAsync(patchReq);
            patchRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 6. ByUser del estudiante ya no retorna la inscripción anulada
            using var byUserReq = CreateAuthorizedRequest(
                HttpMethod.Get,
                $"/api/Inscription/ByUser/{seed.StudentId}",
                seed.StudentId,
                PermissionCodes.ModalidadesGrado.N2MGC);
            var byUserRes = await _client.SendAsync(byUserReq);
            byUserRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var byUserBody = await byUserRes.Content.ReadFromJsonAsync<ApiResponse<List<InscriptionWithStudentsResponseDto>>>();
            byUserBody!.Data.Should().BeEmpty();

            // 7. El estudiante ahora puede registrar una nueva selección de modalidad
            var newDto = new InscriptionWithStudentsCreateDto
            {
                InscriptionModality = new InscriptionModalityCreateDto
                {
                    IdModality = seed.PaModalityId,
                    IdAcademicPeriod = seed.ActivePeriodId
                },
                Students = new List<UserInscriptionModalityCreateDto>
                {
                    new() { Identification = seed.StudentIdentification, IdIdentificationType = seed.IdTypeId }
                }
            };
            using var createReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                "/api/Inscription",
                seed.StudentId,
                PermissionCodes.ModalidadesGrado.N2MGR,
                newDto);
            var createRes = await _client.SendAsync(createReq);
            createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        [Fact]
        public async Task DeleteInscription_AutoCreatedEmptyPracticeAndSaberPro_DeactivatesInitialSkeletonCleanly()
        {
            var seed = await SeedBaseGraphAsync();
            int paInscriptionId;
            int spInscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var paIm = new InscriptionModality
                {
                    IdModality = seed.PaModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PaStage1Id,
                    StatusRegister = true
                };
                var spIm = new InscriptionModality
                {
                    IdModality = seed.SpModalityId,
                    IdStateInscription = seed.NoAplicaStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.SpStage1Id,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().AddRange(paIm, spIm);
                await ctx.SaveChangesAsync();
                paInscriptionId = paIm.Id;
                spInscriptionId = spIm.Id;

                ctx.Set<AcademicPractice>().Add(new AcademicPractice
                {
                    Id = paInscriptionId,
                    IdStateStage = seed.PaInitialStateStageId,
                    Title = "",
                    StatusRegister = true
                });
                ctx.Set<SaberPro>().Add(new SaberPro
                {
                    Id = spInscriptionId,
                    IdStateStage = seed.SpInitialStateStageId,
                    StatusRegister = true
                });
                await ctx.SaveChangesAsync();
            }

            foreach (var id in new[] { paInscriptionId, spInscriptionId })
            {
                using var delReq = CreateAuthorizedRequest(
                    HttpMethod.Delete,
                    $"/api/Inscription/{id}",
                    10,
                    PermissionCodes.ModalidadesGrado.N3MGPE,
                    new DeleteInscriptionModalityDto { Reason = "Error en selección de modalidad sin avance" });
                var res = await _client.SendAsync(delReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<DeleteInscriptionModalityResponseDto>>();
                body!.Data!.DeactivatedInitialExtension.Should().BeTrue();
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                (await ctx.Set<AcademicPractice>().FindAsync(paInscriptionId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<SaberPro>().FindAsync(spInscriptionId))!.StatusRegister.Should().BeFalse();

                // Verificar que desaparecen de repositorios de consulta/exportación de modalidades y detalles
                var paRepo = scope.ServiceProvider.GetRequiredService<Domain.Interfaces.Repositories.IAcademicPracticeRepository>();
                var spRepo = scope.ServiceProvider.GetRequiredService<Domain.Interfaces.Repositories.ISaberProRepository>();
                var dashRepo = scope.ServiceProvider.GetRequiredService<Domain.Interfaces.Repositories.IDashboardRepository>();

                var allPa = await paRepo.GetAllAcademicPracticesWithDetailsPaginatedAsync(1, 100, "CreatedAt", true, new Dictionary<string, string>());
                allPa.Items.Should().NotContain(x => x.AcademicPractice.Id == paInscriptionId);
                (await paRepo.GetAcademicPracticeWithDetailsAsync(paInscriptionId)).Should().BeNull();

                var allSp = await spRepo.GetAllWithDetailsPaginatedAsync(1, 100, "CreatedAt", true, new Dictionary<string, string>());
                allSp.Items.Should().NotContain(x => x.SaberPro.Id == spInscriptionId);
                (await spRepo.GetWithDetailsAsync(spInscriptionId)).Should().BeNull();

                var exportRows = await dashRepo.GetExportRowsAsync(new Domain.Common.Dashboard.DashboardFilter());
                exportRows.Should().NotContain(r => r.InscriptionId == paInscriptionId || r.InscriptionId == spInscriptionId);
            }

            // Verificar bloqueo de mutación post-eliminación sobre esqueleto SaberPro anulado
            using (var patchDeletedReq = CreateAuthorizedRequest(
                HttpMethod.Patch,
                $"/api/SaberPro/{spInscriptionId}",
                10,
                PermissionCodes.SaberPro.N3SPSGR,
                new { observations = "Intento de editar esqueleto eliminado" }))
            {
                var patchRes = await _client.SendAsync(patchDeletedReq);
                patchRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }

        [Fact]
        public async Task DeleteInscription_RoleOnlyStudentPreservesLoginPermissionsAndQueryStringDeleteWorks()
        {
            var seed = await SeedBaseGraphAsync();
            int roleOnlyStudentId;
            int inscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                EnsurePermissions(ctx, PermissionCodes.ModalidadesGrado.N1MG, PermissionCodes.ModalidadesGrado.N2MGR, PermissionCodes.ModalidadesGrado.N2MGC,
                    PermissionCodes.ProyectoGrado.N1PG, PermissionCodes.ProyectoGrado.N2PGP, PermissionCodes.ProyectoGrado.N3PGRP, PermissionCodes.ProyectoGrado.N3PGCP);
                await ctx.SaveChangesAsync();

                var permByCode = ctx.Set<Permission>().ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
                foreach (var code in new[] { PermissionCodes.ModalidadesGrado.N1MG, PermissionCodes.ModalidadesGrado.N2MGR, PermissionCodes.ModalidadesGrado.N2MGC })
                {
                    if (!ctx.Set<RolePermission>().Any(rp => rp.IdRole == seed.StudentRoleId && rp.IdPermission == permByCode[code].Id))
                    {
                        ctx.Set<RolePermission>().Add(new RolePermission
                        {
                            IdRole = seed.StudentRoleId,
                            IdPermission = permByCode[code].Id,
                            StatusRegister = true
                        });
                    }
                }

                var roleOnlyStudent = new User
                {
                    FirstName = "EstudianteRol",
                    LastName = "Puro",
                    Email = $"rolpuro.{Guid.NewGuid():N}@unicesar.edu.co",
                    Identification = Random.Shared.NextInt64(2_000_000_000L, 8_999_999_999L).ToString(),
                    IdIdentificationType = seed.IdTypeId,
                    IdAcademicProgram = seed.ProgramId,
                    StatusRegister = true
                };
                ctx.Set<User>().Add(roleOnlyStudent);
                await ctx.SaveChangesAsync();
                roleOnlyStudentId = roleOnlyStudent.Id;

                ctx.Set<UserRole>().Add(new UserRole
                {
                    IdUser = roleOnlyStudentId,
                    IdRole = seed.StudentRoleId,
                    StatusRegister = true
                });

                // Sembrar permisos base de rol tal como hace AssignPermissionsOnRoleAssignedHandler en el registro real
                foreach (var code in new[] { PermissionCodes.ModalidadesGrado.N1MG, PermissionCodes.ModalidadesGrado.N2MGR, PermissionCodes.ModalidadesGrado.N2MGC })
                {
                    ctx.Set<UserPermission>().Add(new UserPermission
                    {
                        IdUser = roleOnlyStudentId,
                        IdPermission = permByCode[code].Id,
                        OperationRegister = $"Asignación inicial por Rol ID: {seed.StudentRoleId}",
                        StatusRegister = true
                    });
                }
                await ctx.SaveChangesAsync();

                var im = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PgStage1Id,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = roleOnlyStudentId,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                await ctx.SaveChangesAsync();

                // Otorgar permisos progresivos iniciales de modalidad (DomainEvent)
                var uow = scope.ServiceProvider.GetRequiredService<Domain.Interfaces.Repositories.IUnitOfWork>();
                await Application.Features.Shared.Services.PermissionAssignmentService.AssignPermissionsToInscriptionUsersAsync(
                    uow,
                    inscriptionId,
                    Application.Features.Shared.Services.PermissionAssignmentService.GetInitialStudentPermissionsForModality(ModalityCodes.ProyectoGrado),
                    10);
                await uow.CommitAsync();
            }

            // Ejecutar DELETE pasando ?reason=... por querystring SIN body JSON ni Content-Type (no debe dar 415)
            using (var queryDelReq = CreateAuthorizedRequest(
                HttpMethod.Delete,
                $"/api/Inscription/{inscriptionId}?reason=" + Uri.EscapeDataString("Anulación por querystring sin body JSON"),
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE,
                body: null))
            {
                var delRes = await _client.SendAsync(queryDelReq);
                delRes.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var userInfoRepo = scope.ServiceProvider.GetRequiredService<Domain.Interfaces.Repositories.IUserInfoRepository>();
                var loginData = await userInfoRepo.GetUserLoginDataAsync(roleOnlyStudentId);
                var permCodes = loginData.Permissions.Select(p => p.Code).ToList();
                permCodes.Should().Contain(PermissionCodes.ModalidadesGrado.N2MGR);
                permCodes.Should().Contain(PermissionCodes.ModalidadesGrado.N2MGC);
                permCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N3PGRP);

                // Invariante de Seguridad: si el administrador desactiva manualmente TODOS los UserPermission,
                // NO debe caer en fallback a RolePermission (debe retornar 0 permisos).
                var allPerms = ctx.Set<UserPermission>().Where(up => up.IdUser == roleOnlyStudentId).ToList();
                foreach (var up in allPerms) up.StatusRegister = false;
                await ctx.SaveChangesAsync();

                var disabledLoginData = await userInfoRepo.GetUserLoginDataAsync(roleOnlyStudentId);
                disabledLoginData.Permissions.Should().BeEmpty();
            }
        }

        [Fact]
        public async Task DeleteInscription_WithDownstreamProgressExtensionsDocsTeachersAndMultiPhasePerms_CascadeSoftDeletesAtomically()
        {
            var seed = await SeedBaseGraphAsync();
            int pgAdvancedId;
            int closedPeriodApprovedId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                EnsurePermissions(ctx,
                    PermissionCodes.ProyectoGrado.N2PGA,
                    PermissionCodes.ProyectoGrado.N3PGRA,
                    PermissionCodes.ProyectoGrado.N3PGCA,
                    PermissionCodes.ProyectoGrado.N2PGPR,
                    PermissionCodes.ProyectoGrado.N3PGRPR,
                    PermissionCodes.ProyectoGrado.N3PGCPR,
                    PermissionCodes.ProyectoGrado.N2PGSU,
                    PermissionCodes.ProyectoGrado.N3PGCSU);
                await ctx.SaveChangesAsync();

                var imAdvanced = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PgStage2Id,
                    StatusRegister = true
                };
                var imClosed = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ClosedPeriodId,
                    IdStageModality = seed.PgStage1Id,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().AddRange(imAdvanced, imClosed);
                await ctx.SaveChangesAsync();

                pgAdvancedId = imAdvanced.Id;
                closedPeriodApprovedId = imClosed.Id;

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = pgAdvancedId,
                    IdUser = seed.StudentId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                ctx.Set<Proposal>().Add(new Proposal
                {
                    Id = pgAdvancedId,
                    Title = "Sistema IA",
                    IdStateStage = seed.PaInitialStateStageId,
                    StatusRegister = true
                });

                ctx.Set<PreliminaryProject>().Add(new PreliminaryProject
                {
                    Id = pgAdvancedId,
                    IdStateStage = seed.PaAdvancedStateStageId,
                    StatusRegister = true
                });

                ctx.Set<ProjectFinal>().Add(new ProjectFinal
                {
                    Id = pgAdvancedId,
                    IdStateStage = seed.PaAdvancedStateStageId,
                    StatusRegister = true
                });

                ctx.Set<ProjectPresentation>().Add(new ProjectPresentation
                {
                    Id = pgAdvancedId,
                    IdStateStage = seed.PaAdvancedStateStageId,
                    AttemptNumber = 1,
                    StatusRegister = true
                });

                ctx.Set<Document>().Add(new Document
                {
                    IdInscriptionModality = pgAdvancedId,
                    IdDocumentType = seed.DocTypeId,
                    Name = "anteproyecto.pdf",
                    OriginalFileName = "anteproyecto.pdf",
                    StoredFileName = "guid.pdf",
                    StoragePath = "files/guid.pdf",
                    MimeType = "application/pdf",
                    FileSize = 1024,
                    StatusRegister = true
                });

                ctx.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = pgAdvancedId,
                    IdTeacher = seed.TeacherId,
                    IdTypeTeachingAssignment = seed.TeacherTypeId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                ctx.Set<Evaluation>().Add(new Evaluation
                {
                    EntityType = nameof(Proposal),
                    EntityId = pgAdvancedId,
                    IdEvaluator = seed.TeacherId,
                    IdEvaluationType = seed.EvalTypeProposalId,
                    Observations = "Revisión de fase posterior",
                    StatusRegister = true
                });

                // Permisos progresivos PG de todas las fases + permiso base de rol N2MGR
                var allPgCodes = new[]
                {
                    PermissionCodes.ModalidadesGrado.N2MGR,
                    PermissionCodes.ProyectoGrado.N1PG,
                    PermissionCodes.ProyectoGrado.N2PGP,
                    PermissionCodes.ProyectoGrado.N3PGRP,
                    PermissionCodes.ProyectoGrado.N3PGCP,
                    PermissionCodes.ProyectoGrado.N2PGA,
                    PermissionCodes.ProyectoGrado.N3PGRA,
                    PermissionCodes.ProyectoGrado.N3PGCA,
                    PermissionCodes.ProyectoGrado.N2PGPR,
                    PermissionCodes.ProyectoGrado.N3PGRPR,
                    PermissionCodes.ProyectoGrado.N3PGCPR,
                    PermissionCodes.ProyectoGrado.N2PGSU,
                    PermissionCodes.ProyectoGrado.N3PGCSU
                };
                var permsToGrant = ctx.Set<Permission>().Where(p => allPgCodes.Contains(p.Code)).ToList();
                foreach (var p in permsToGrant)
                {
                    ctx.Set<UserPermission>().Add(new UserPermission
                    {
                        IdUser = seed.StudentId,
                        IdPermission = p.Id,
                        StatusRegister = true,
                        OperationRegister = "Asignado automáticamente por DomainEvent"
                    });
                }

                await ctx.SaveChangesAsync();
            }

            // 1. Verificar resumen de impacto en deletion-eligibility (permitido sin restricción de etapa)
            using (var eligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/Inscription/{pgAdvancedId}/deletion-eligibility", 10, PermissionCodes.ModalidadesGrado.N3MGPE))
            {
                var eligRes = await _client.SendAsync(eligReq);
                eligRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var elig = (await eligRes.Content.ReadFromJsonAsync<ApiResponse<InscriptionDeletionEligibilityDto>>())!.Data!;
                elig.CanDelete.Should().BeTrue();
                elig.BlockingReasons.Should().BeEmpty();
                elig.CurrentStageName.Should().Be("Fase Anteproyecto");
                elig.HasDownstreamProgress.Should().BeTrue();
                elig.ActiveDocumentsCount.Should().Be(1);
                elig.ActiveTeachersCount.Should().Be(1);
                elig.ActiveEvaluationsCount.Should().Be(1);
                elig.ActiveStudentsCount.Should().Be(1);
                elig.WillDeactivateInitialExtension.Should().BeTrue();
                elig.WillRevokeModalityPermissions.Should().BeTrue();
            }

            // 2. Ejecutar anulación atómica en cascada
            using (var delReq = CreateAuthorizedRequest(
                HttpMethod.Delete,
                $"/api/Inscription/{pgAdvancedId}",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE,
                new DeleteInscriptionModalityDto { Reason = "Anulación administrativa en cascada por cambio de modalidad aprobado" }))
            {
                var delRes = await _client.SendAsync(delReq);
                delRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var delBody = (await delRes.Content.ReadFromJsonAsync<ApiResponse<DeleteInscriptionModalityResponseDto>>())!.Data!;
                delBody.DeactivatedInitialExtension.Should().BeTrue();
                delBody.DeactivatedExtensionsCount.Should().Be(4);
                delBody.DeactivatedDocumentsCount.Should().Be(1);
                delBody.DeactivatedTeachingAssignmentsCount.Should().Be(1);
                delBody.DeactivatedEvaluationsCount.Should().Be(1);
                delBody.DeactivatedStudentLinksCount.Should().Be(1);
                delBody.RevokedModalityPermissionsCount.Should().Be(12);
            }

            // 3. Verificar estado final en BD
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                (await ctx.Set<InscriptionModality>().FindAsync(pgAdvancedId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<Proposal>().FindAsync(pgAdvancedId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<PreliminaryProject>().FindAsync(pgAdvancedId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<ProjectFinal>().FindAsync(pgAdvancedId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<ProjectPresentation>().FindAsync(pgAdvancedId))!.StatusRegister.Should().BeFalse();

                var doc = ctx.Set<Document>().Single(d => d.IdInscriptionModality == pgAdvancedId);
                doc.StatusRegister.Should().BeFalse();
                doc.OperationRegister.Should().Be("ANULADO_POR_INSCRIPCION");

                var ta = ctx.Set<TeachingAssignment>().Single(t => t.IdInscriptionModality == pgAdvancedId);
                ta.StatusRegister.Should().BeFalse();
                ta.RevocationDate.Should().NotBeNull();
                ta.OperationRegister.Should().Be("ANULADO_POR_INSCRIPCION");

                var propEval = ctx.Set<Evaluation>().Single(e => e.EntityType == nameof(Proposal) && e.EntityId == pgAdvancedId);
                propEval.StatusRegister.Should().BeFalse();

                ctx.Set<Evaluation>().Any(e =>
                    e.EntityType == nameof(InscriptionModality) &&
                    e.EntityId == pgAdvancedId &&
                    e.Result == "ANULADO" &&
                    e.StatusRegister).Should().BeTrue();

                var activeStudentPermCodes = (from up in ctx.Set<UserPermission>()
                                              join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                                              where up.IdUser == seed.StudentId && up.StatusRegister
                                              select p.Code).ToList();
                activeStudentPermCodes.Should().Contain(PermissionCodes.ModalidadesGrado.N2MGR);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N1PG);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGA);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGPR);
                activeStudentPermCodes.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGSU);
            }

            // 4. Intentar eliminar una inscripción ya inactiva -> CanDelete = false y 400 BadRequest
            using (var alreadyDeletedEligReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/Inscription/{pgAdvancedId}/deletion-eligibility", 10, PermissionCodes.ModalidadesGrado.N3MGPE))
            {
                var res = await _client.SendAsync(alreadyDeletedEligReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
                var elig = (await res.Content.ReadFromJsonAsync<ApiResponse<InscriptionDeletionEligibilityDto>>())!.Data!;
                elig.CanDelete.Should().BeFalse();
                elig.BlockingReasons.Should().Contain(r => r.Contains("eliminada/inactiva"));
            }

            using (var alreadyDeletedDelReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{pgAdvancedId}", 10, PermissionCodes.ModalidadesGrado.N3MGPE, new DeleteInscriptionModalityDto { Reason = "Segundo intento sobre inactiva" }))
            {
                (await _client.SendAsync(alreadyDeletedDelReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 5. Período cerrado: permitido para usuario con N3MGPE
            using (var closedDelReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{closedPeriodApprovedId}", 10, PermissionCodes.ModalidadesGrado.N3MGPE, new DeleteInscriptionModalityDto { Reason = "Depuración administrativa de período anterior" }))
            {
                (await _client.SendAsync(closedDelReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // 6. Verificar RBAC: N3MGPE puede listar pero NO aprobar/rechazar (PATCH requiere N3MGPR -> 403 Forbidden)
            using var listReq = CreateAuthorizedRequest(HttpMethod.Get, "/api/Inscription?pageNumber=1&pageSize=10", 10, PermissionCodes.ModalidadesGrado.N3MGPE);
            (await _client.SendAsync(listReq)).StatusCode.Should().Be(HttpStatusCode.OK);

            using var patchDeniedReq = CreateAuthorizedRequest(
                HttpMethod.Patch,
                $"/api/InscriptionModality/{pgAdvancedId}",
                10,
                PermissionCodes.ModalidadesGrado.N3MGPE,
                new { idStateInscription = seed.ApprovedStateId });
            (await _client.SendAsync(patchDeniedReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task DeleteInscription_MultiModalityAdvancedStages_PaEmpAndArticle_CascadeSoftDeletesAndRevokesAllPermissions()
        {
            var seed = await SeedBaseGraphAsync();
            int paInscId;
            int empInscId;
            int artInscId;
            int paStudentId;
            int empStudentId;
            int artStudentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var empModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.Emprendimiento)
                    ?? new Modality { Code = ModalityCodes.Emprendimiento, Name = "Emprendimiento", MaxStudents = 2, StatusRegister = true };
                if (empModality.Id == 0) ctx.Set<Modality>().Add(empModality);

                var artModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.PublicacionArticulo)
                    ?? new Modality { Code = ModalityCodes.PublicacionArticulo, Name = "Publicacion Articulo", MaxStudents = 1, StatusRegister = true };
                if (artModality.Id == 0) ctx.Set<Modality>().Add(artModality);

                var juradoType = ctx.Set<TypeTeachingAssignment>().FirstOrDefault(x => x.Code == "JURADO_EVALUADOR")
                    ?? new TypeTeachingAssignment { Code = "JURADO_EVALUADOR", Name = "Jurado Evaluador", StatusRegister = true };
                if (juradoType.Id == 0) ctx.Set<TypeTeachingAssignment>().Add(juradoType);

                var asesorType = ctx.Set<TypeTeachingAssignment>().FirstOrDefault(x => x.Code == "ASESOR")
                    ?? new TypeTeachingAssignment { Code = "ASESOR", Name = "Asesor", StatusRegister = true };
                if (asesorType.Id == 0) ctx.Set<TypeTeachingAssignment>().Add(asesorType);

                await ctx.SaveChangesAsync();

                var paStage3 = new StageModality { IdModality = seed.PaModalityId, Code = StageModalityCodes.PaFaseEvaluacion, Name = "Fase 2 Evaluacion PA", StageOrder = 3, StatusRegister = true };
                var empStage2 = new StageModality { IdModality = empModality.Id, Code = StageModalityCodes.EmpFasePlanNegocio, Name = "Fase 2 Plan Negocios", StageOrder = 2, StatusRegister = true };
                var artStage2 = new StageModality { IdModality = artModality.Id, Code = "ART_S2_" + Guid.NewGuid().ToString("N")[..4], Name = "Fase 2 Articulo", StageOrder = 2, StatusRegister = true };
                ctx.Set<StageModality>().AddRange(paStage3, empStage2, artStage2);
                await ctx.SaveChangesAsync();

                var empState = new StateStage { IdStageModality = empStage2.Id, Code = "EMP_ADV_" + Guid.NewGuid().ToString("N")[..4], Name = "En Revision Plan", StatusRegister = true };
                var artState = new StateStage { IdStageModality = artStage2.Id, Code = "ART_ADV_" + Guid.NewGuid().ToString("N")[..4], Name = "En Revision Art", StatusRegister = true };
                ctx.Set<StateStage>().AddRange(empState, artState);

                EnsurePermissions(ctx,
                    PermissionCodes.PracticaAcademica.N2PAF1,
                    PermissionCodes.PracticaAcademica.N3PAF1R,
                    PermissionCodes.PracticaAcademica.N3PAF1C,
                    PermissionCodes.PracticaAcademica.N2PAF2,
                    PermissionCodes.PracticaAcademica.N3PAF2R,
                    PermissionCodes.PracticaAcademica.N3PAF2C,
                    PermissionCodes.Emprendimiento.N1EM,
                    PermissionCodes.Emprendimiento.N2EMR,
                    PermissionCodes.Emprendimiento.N2EMC,
                    PermissionCodes.PublicacionArticulo.N1PC,
                    PermissionCodes.PublicacionArticulo.N2PCR,
                    PermissionCodes.PublicacionArticulo.N2PCC);

                var suffix = Guid.NewGuid().ToString("N")[..6];
                User MakeStudent(string name, string prefix) => new()
                {
                    FirstName = name,
                    LastName = "Multi",
                    Email = $"{name.ToLowerInvariant()}.{suffix}@unicesar.edu.co",
                    Identification = prefix + suffix,
                    IdIdentificationType = seed.IdTypeId,
                    IdAcademicProgram = seed.ProgramId,
                    StatusRegister = true
                };
                var paStudent = MakeStudent("PaEst", "410");
                var empStudent = MakeStudent("EmpEst", "420");
                var artStudent = MakeStudent("ArtEst", "430");
                ctx.Set<User>().AddRange(paStudent, empStudent, artStudent);
                await ctx.SaveChangesAsync();

                paStudentId = paStudent.Id;
                empStudentId = empStudent.Id;
                artStudentId = artStudent.Id;

                var paIm = new InscriptionModality { IdModality = seed.PaModalityId, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = paStage3.Id, StatusRegister = true };
                var empIm = new InscriptionModality { IdModality = empModality.Id, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = empStage2.Id, StatusRegister = true };
                var artIm = new InscriptionModality { IdModality = artModality.Id, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = artStage2.Id, StatusRegister = true };
                ctx.Set<InscriptionModality>().AddRange(paIm, empIm, artIm);
                await ctx.SaveChangesAsync();

                paInscId = paIm.Id;
                empInscId = empIm.Id;
                artInscId = artIm.Id;

                ctx.Set<UserInscriptionModality>().AddRange(
                    new UserInscriptionModality { IdInscriptionModality = paInscId, IdUser = paStudentId, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = empInscId, IdUser = empStudentId, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = artInscId, IdUser = artStudentId, IsConfirmed = true, StatusRegister = true });

                ctx.Set<AcademicPractice>().Add(new AcademicPractice { Id = paInscId, IdStateStage = seed.PaAdvancedStateStageId, Title = "Practica Avanzada", StatusRegister = true });
                ctx.Set<Entrepreneurship>().Add(new Entrepreneurship { Id = empInscId, IdStateStage = empState.Id, InitiativeTitle = "Startup Agro", StatusRegister = true });
                ctx.Set<ScientificArticle>().Add(new ScientificArticle { Id = artInscId, IdStateStage = artState.Id, ArticleTitle = "IA en Salud", StatusRegister = true });

                ctx.Set<Document>().AddRange(
                    new Document { IdInscriptionModality = paInscId, IdDocumentType = seed.DocTypeId, Name = "pa.pdf", OriginalFileName = "pa.pdf", StoredFileName = "pa.pdf", StoragePath = "files/pa.pdf", MimeType = "application/pdf", FileSize = 512, StatusRegister = true },
                    new Document { IdInscriptionModality = empInscId, IdDocumentType = seed.DocTypeId, Name = "emp.pdf", OriginalFileName = "emp.pdf", StoredFileName = "emp.pdf", StoragePath = "files/emp.pdf", MimeType = "application/pdf", FileSize = 512, StatusRegister = true },
                    new Document { IdInscriptionModality = artInscId, IdDocumentType = seed.DocTypeId, Name = "art.pdf", OriginalFileName = "art.pdf", StoredFileName = "art.pdf", StoragePath = "files/art.pdf", MimeType = "application/pdf", FileSize = 512, StatusRegister = true });

                ctx.Set<TeachingAssignment>().AddRange(
                    new TeachingAssignment { IdInscriptionModality = paInscId, IdTeacher = seed.TeacherId, IdTypeTeachingAssignment = juradoType.Id, IsConfirmed = true, StatusRegister = true },
                    new TeachingAssignment { IdInscriptionModality = empInscId, IdTeacher = seed.TeacherId, IdTypeTeachingAssignment = asesorType.Id, IsConfirmed = true, StatusRegister = true });

                ctx.Set<Evaluation>().Add(new Evaluation
                {
                    EntityType = nameof(ScientificArticle),
                    EntityId = artInscId,
                    IdEvaluator = seed.TeacherId,
                    IdEvaluationType = seed.EvalTypeProposalId,
                    Observations = "Observación artículo",
                    StatusRegister = true
                });

                void GrantAutoPerms(int uid, params string[] codes)
                {
                    var perms = ctx.Set<Permission>().Where(p => codes.Contains(p.Code)).ToList();
                    foreach (var p in perms)
                    {
                        ctx.Set<UserPermission>().Add(new UserPermission
                        {
                            IdUser = uid,
                            IdPermission = p.Id,
                            StatusRegister = true,
                            OperationRegister = "Asignado automáticamente por DomainEvent"
                        });
                    }
                }

                GrantAutoPerms(paStudentId,
                    PermissionCodes.PracticaAcademica.N1PA,
                    PermissionCodes.PracticaAcademica.N2PAF0, PermissionCodes.PracticaAcademica.N3PAF0R, PermissionCodes.PracticaAcademica.N3PAF0C,
                    PermissionCodes.PracticaAcademica.N2PAF1, PermissionCodes.PracticaAcademica.N3PAF1R, PermissionCodes.PracticaAcademica.N3PAF1C,
                    PermissionCodes.PracticaAcademica.N2PAF2, PermissionCodes.PracticaAcademica.N3PAF2R, PermissionCodes.PracticaAcademica.N3PAF2C);
                GrantAutoPerms(empStudentId,
                    PermissionCodes.Emprendimiento.N1EM, PermissionCodes.Emprendimiento.N2EMR, PermissionCodes.Emprendimiento.N2EMC);
                GrantAutoPerms(artStudentId,
                    PermissionCodes.PublicacionArticulo.N1PC, PermissionCodes.PublicacionArticulo.N2PCR, PermissionCodes.PublicacionArticulo.N2PCC);

                await ctx.SaveChangesAsync();
            }

            foreach (var id in new[] { paInscId, empInscId, artInscId })
            {
                using var delReq = CreateAuthorizedRequest(
                    HttpMethod.Delete,
                    $"/api/Inscription/{id}",
                    10,
                    PermissionCodes.ModalidadesGrado.N3MGPE,
                    new DeleteInscriptionModalityDto { Reason = "Anulación en cascada multi-modalidad fase avanzada" });
                var delRes = await _client.SendAsync(delReq);
                delRes.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                (await ctx.Set<AcademicPractice>().FindAsync(paInscId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<Entrepreneurship>().FindAsync(empInscId))!.StatusRegister.Should().BeFalse();
                (await ctx.Set<ScientificArticle>().FindAsync(artInscId))!.StatusRegister.Should().BeFalse();

                ctx.Set<Document>().Where(d => d.IdInscriptionModality == paInscId || d.IdInscriptionModality == empInscId || d.IdInscriptionModality == artInscId)
                    .All(d => !d.StatusRegister).Should().BeTrue();

                ctx.Set<TeachingAssignment>().Where(t => t.IdInscriptionModality == paInscId || t.IdInscriptionModality == empInscId)
                    .All(t => !t.StatusRegister && t.RevocationDate != null).Should().BeTrue();

                ctx.Set<Evaluation>().Single(e => e.EntityType == nameof(ScientificArticle) && e.EntityId == artInscId)
                    .StatusRegister.Should().BeFalse();

                ctx.Set<UserPermission>().Any(up => up.IdUser == paStudentId && up.StatusRegister).Should().BeFalse();
                ctx.Set<UserPermission>().Any(up => up.IdUser == empStudentId && up.StatusRegister).Should().BeFalse();
                ctx.Set<UserPermission>().Any(up => up.IdUser == artStudentId && up.StatusRegister).Should().BeFalse();
            }
        }
    }
}
