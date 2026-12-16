using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Responses;
using Application.Shared.DTOs.InscriptionWithStudents;
using Application.Shared.DTOs.Users;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests.Integration.Inscription
{
    public class ManageInscriptionStudentsTests : IntegrationTestBase
    {
        public ManageInscriptionStudentsTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private sealed record SeededGraph(
            int Student1Id,
            int Student2Id,
            string Student2Ident,
            int Student3Id,
            int BusyStudentId,
            int PgModalityId,
            int PaModalityId,
            int ApprovedStateId,
            int PendingStateId,
            int RejectedStateId,
            int ActivePeriodId,
            int PgStage1Id,
            int PgStage2Id,
            int FinalOverallStateStageId);

        private async Task<SeededGraph> SeedAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var idType = ctx.Set<IdentificationType>().FirstOrDefault(x => x.Code == "CC")
                ?? new IdentificationType { Code = "CC", Name = "Cedula", StatusRegister = true };
            if (idType.Id == 0) ctx.Set<IdentificationType>().Add(idType);

            var program = ctx.Set<AcademicProgram>().FirstOrDefault(x => x.Code == "ING_SIS_INT")
                ?? new AcademicProgram { Code = "ING_SIS_INT", Name = "Ingenieria Sistemas", StatusRegister = true };
            if (program.Id == 0) ctx.Set<AcademicProgram>().Add(program);

            var studentRole = ctx.Set<Role>().FirstOrDefault(x => x.Code == "STUDENT")
                ?? new Role { Code = "STUDENT", Name = "Estudiante", StatusRegister = true };
            if (studentRole.Id == 0) ctx.Set<Role>().Add(studentRole);

            var period = new AcademicPeriod
            {
                Code = "2026-2-" + Guid.NewGuid().ToString("N")[..4],
                StartDate = DateTimeOffset.UtcNow.AddMonths(-1),
                EndDate = DateTimeOffset.UtcNow.AddMonths(4),
                StatusRegister = true
            };
            ctx.Set<AcademicPeriod>().Add(period);

            var pgModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.ProyectoGrado)
                ?? new Modality { Code = ModalityCodes.ProyectoGrado, Name = "Proyecto de Grado", RequiresApproval = true, MaxStudents = 2, StatusRegister = true };
            if (pgModality.Id == 0) ctx.Set<Modality>().Add(pgModality);
            else pgModality.MaxStudents = 2;

            var paModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.PracticaAcademica)
                ?? new Modality { Code = ModalityCodes.PracticaAcademica, Name = "Practica Academica", RequiresApproval = true, MaxStudents = 1, StatusRegister = true };
            if (paModality.Id == 0) ctx.Set<Modality>().Add(paModality);

            var approvedState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Aprobado)
                ?? new StateInscription { Code = StateInscriptionCodes.Aprobado, Name = "Aprobada", IsFinalStateForStage = true, StatusRegister = true };
            if (approvedState.Id == 0) ctx.Set<StateInscription>().Add(approvedState);

            var pendingState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Pendiente)
                ?? new StateInscription { Code = StateInscriptionCodes.Pendiente, Name = "Pendiente", IsInitialState = true, StatusRegister = true };
            if (pendingState.Id == 0) ctx.Set<StateInscription>().Add(pendingState);

            var rejectedState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Rechazado)
                ?? new StateInscription { Code = StateInscriptionCodes.Rechazado, Name = "Rechazada", IsFinalStateForStage = true, IsRejectionState = true, StatusRegister = true };
            if (rejectedState.Id == 0) ctx.Set<StateInscription>().Add(rejectedState);

            var evalTypeInsc = ctx.Set<EvaluationType>().FirstOrDefault(x => x.Code == EvaluationTypeCodes.InscriptionModality)
                ?? new EvaluationType { Code = EvaluationTypeCodes.InscriptionModality, Name = "Evaluacion Inscripcion", StatusRegister = true };
            if (evalTypeInsc.Id == 0) ctx.Set<EvaluationType>().Add(evalTypeInsc);

            await ctx.SaveChangesAsync();

            var pgStage1 = new StageModality { IdModality = pgModality.Id, Code = StageModalityCodes.PgFasePropuesta, Name = "Propuesta", StageOrder = 1, StatusRegister = true };
            var pgStage2 = new StageModality { IdModality = pgModality.Id, Code = StageModalityCodes.PgFaseAnteproyecto, Name = "Anteproyecto", StageOrder = 2, StatusRegister = true };
            ctx.Set<StageModality>().AddRange(pgStage1, pgStage2);
            await ctx.SaveChangesAsync();

            var finalOverallState = new StateStage
            {
                IdStageModality = pgStage2.Id,
                Code = "PG_FINAL_GLOBAL_" + Guid.NewGuid().ToString("N")[..4],
                Name = "Aprobado Final Global",
                IsFinalStateForStage = true,
                IsFinalStateForModalityOverall = true,
                StatusRegister = true
            };
            ctx.Set<StateStage>().Add(finalOverallState);

            var suffix = Guid.NewGuid().ToString("N")[..6];
            User MakeStudent(string first, string ident) => new()
            {
                FirstName = first,
                LastName = "Tester",
                Email = $"{first.ToLowerInvariant()}.{suffix}@unicesar.edu.co",
                Identification = ident,
                IdIdentificationType = idType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };

            var s1 = MakeStudent("Uno", "710" + suffix);
            var s2Ident = "720" + suffix;
            var s2 = MakeStudent("Dos", s2Ident);
            var s3 = MakeStudent("Tres", "730" + suffix);
            var sBusy = MakeStudent("Ocupado", "740" + suffix);
            ctx.Set<User>().AddRange(s1, s2, s3, sBusy);
            await ctx.SaveChangesAsync();

            foreach (var uid in new[] { s1.Id, s2.Id, s3.Id, sBusy.Id })
            {
                ctx.Set<UserRole>().Add(new UserRole { IdUser = uid, IdRole = studentRole.Id, StatusRegister = true });
            }

            // Inscripción activa previa para sBusy
            var busyInsc = new InscriptionModality
            {
                IdModality = paModality.Id,
                IdStateInscription = pendingState.Id,
                IdAcademicPeriod = period.Id,
                StatusRegister = true
            };
            ctx.Set<InscriptionModality>().Add(busyInsc);
            await ctx.SaveChangesAsync();

            ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
            {
                IdInscriptionModality = busyInsc.Id,
                IdUser = sBusy.Id,
                IsConfirmed = true,
                StatusRegister = true
            });

            // Permisos progresivos PG + base N2MGR
            var existingCodes = ctx.Set<Permission>().Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var code in new[]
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
            })
            {
                if (!existingCodes.Contains(code))
                    ctx.Set<Permission>().Add(new Permission { Code = code, Description = code, StatusRegister = true });
            }
            await ctx.SaveChangesAsync();

            var n2mgr = ctx.Set<Permission>().First(p => p.Code == PermissionCodes.ModalidadesGrado.N2MGR);
            if (!ctx.Set<RolePermission>().Any(rp => rp.IdRole == studentRole.Id && rp.IdPermission == n2mgr.Id))
            {
                ctx.Set<RolePermission>().Add(new RolePermission { IdRole = studentRole.Id, IdPermission = n2mgr.Id, StatusRegister = true });
            }
            ctx.Set<UserPermission>().Add(new UserPermission
            {
                IdUser = s2.Id,
                IdPermission = n2mgr.Id,
                StatusRegister = true,
                OperationRegister = "Asignación inicial por Rol"
            });

            await ctx.SaveChangesAsync();

            return new SeededGraph(
                s1.Id,
                s2.Id,
                s2Ident,
                s3.Id,
                sBusy.Id,
                pgModality.Id,
                paModality.Id,
                approvedState.Id,
                pendingState.Id,
                rejectedState.Id,
                period.Id,
                pgStage1.Id,
                pgStage2.Id,
                finalOverallState.Id);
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
        [InlineData(PermissionCodes.ModalidadesGrado.N3MGPE)]
        [InlineData(PermissionCodes.Configuraciones.N3CFSU)]
        public async Task AddAndRemoveStudent_WithoutN3MGPI_ReturnsForbidden(string unauthorizedPerm)
        {
            var seed = await SeedAsync();
            int inscriptionId;
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PgStage2Id,
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;
            }

            using var addReq = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{inscriptionId}/students", 10, unauthorizedPerm, new AddStudentToInscriptionDto { UserId = seed.Student2Id });
            (await _client.SendAsync(addReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            using var remReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{inscriptionId}/students/{seed.Student1Id}", 10, unauthorizedPerm);
            (await _client.SendAsync(remReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task AddAndRemoveStudent_HappyPathSyncsCurrentStagePermissionsAndEnforcesBusinessRules()
        {
            var seed = await SeedAsync();
            int inscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.PgModalityId,
                    IdStateInscription = seed.ApprovedStateId,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStageModality = seed.PgStage2Id, // Fase Anteproyecto (StageOrder = 2)
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = seed.Student1Id,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                await ctx.SaveChangesAsync();
            }

            // 0. Verificar que GET /api/Inscription (GetAll) retorna MaxStudents real de la modalidad (2 para PROYECTO_GRADO)
            using (var listReq = CreateAuthorizedRequest(HttpMethod.Get, "/api/Inscription?pageNumber=1&pageSize=100", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                var listRes = await _client.SendAsync(listReq);
                listRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var listBody = await listRes.Content.ReadFromJsonAsync<ApiResponse<Domain.Common.PaginatedResult<InscriptionWithStudentsResponseDto>>>();
                var pgRow = listBody!.Data!.Items.FirstOrDefault(x => x.InscriptionModality.Id == inscriptionId);
                pgRow.Should().NotBeNull();
                pgRow!.MaxStudents.Should().Be(2);
            }

            // 1. Verificar student-lookup autorizado con N3MGPI
            using (var lookupReq = CreateAuthorizedRequest(HttpMethod.Get, $"/api/User/student-lookup?identification={seed.Student2Ident}", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                var lookupRes = await _client.SendAsync(lookupReq);
                lookupRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var lookupBody = await lookupRes.Content.ReadFromJsonAsync<ApiResponse<StudentLookupDto>>();
                lookupBody!.Data!.Identification.Should().Be(seed.Student2Ident);
            }

            // 2. Rechazar si el estudiante ya tiene otra inscripción activa
            using (var busyReq = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{inscriptionId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = seed.BusyStudentId }))
            {
                var busyRes = await _client.SendAsync(busyReq);
                busyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 3. Agregar Student2 (camino feliz en Fase Anteproyecto)
            using (var addReq = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{inscriptionId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = seed.Student2Id }))
            {
                var addRes = await _client.SendAsync(addReq);
                addRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await addRes.Content.ReadFromJsonAsync<ApiResponse<InscriptionWithStudentsResponseDto>>();
                body!.Data!.Students.Should().HaveCount(2);
                body.Data.Students.Should().Contain(s => s.IdUser == seed.Student2Id && s.IsConfirmed);
            }

            // Verificar que Student2 recibió permisos acumulados de Propuesta + Anteproyecto (y NO Proyecto/Sustentación)
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var s2Link = ctx.Set<UserInscriptionModality>().Single(x => x.IdInscriptionModality == inscriptionId && x.IdUser == seed.Student2Id);
                s2Link.StatusRegister.Should().BeTrue();
                s2Link.IsConfirmed.Should().BeTrue();
                s2Link.OperationRegister.Should().Be("AGREGADO_ADMIN_INTEGRANTE");

                var s2Perms = (from up in ctx.Set<UserPermission>()
                               join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                               where up.IdUser == seed.Student2Id && up.StatusRegister
                               select p.Code).ToList();

                s2Perms.Should().Contain(new[]
                {
                    PermissionCodes.ProyectoGrado.N1PG,
                    PermissionCodes.ProyectoGrado.N2PGP,
                    PermissionCodes.ProyectoGrado.N3PGRP,
                    PermissionCodes.ProyectoGrado.N3PGCP,
                    PermissionCodes.ProyectoGrado.N2PGA,
                    PermissionCodes.ProyectoGrado.N3PGRA,
                    PermissionCodes.ProyectoGrado.N3PGCA
                });
                s2Perms.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGPR);
                s2Perms.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGSU);
            }

            // 4. Rechazar si supera MaxStudents (= 2)
            using (var maxReq = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{inscriptionId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = seed.Student3Id }))
            {
                var maxRes = await _client.SendAsync(maxReq);
                maxRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 5. Retirar a Student2 (camino feliz) y verificar revocación de permisos PG preservando N2MGR
            using (var remReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{inscriptionId}/students/{seed.Student2Id}", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                var remRes = await _client.SendAsync(remReq);
                remRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await remRes.Content.ReadFromJsonAsync<ApiResponse<InscriptionWithStudentsResponseDto>>();
                body!.Data!.Students.Should().HaveCount(1);
                body.Data.Students.Single().IdUser.Should().Be(seed.Student1Id);
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var s2Link = ctx.Set<UserInscriptionModality>().Single(x => x.IdInscriptionModality == inscriptionId && x.IdUser == seed.Student2Id);
                s2Link.StatusRegister.Should().BeFalse();
                s2Link.OperationRegister.Should().Be("REVOCADO_ADMIN_INTEGRANTE");

                var s2ActivePerms = (from up in ctx.Set<UserPermission>()
                                     join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                                     where up.IdUser == seed.Student2Id && up.StatusRegister
                                     select p.Code).ToList();
                s2ActivePerms.Should().Contain(PermissionCodes.ModalidadesGrado.N2MGR);
                s2ActivePerms.Should().NotContain(PermissionCodes.ProyectoGrado.N1PG);
                s2ActivePerms.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGA);
            }

            // 6. Regla mínimo 1 estudiante: intentar retirar al único estudiante restante -> 400 BadRequest
            using (var lastReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{inscriptionId}/students/{seed.Student1Id}", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                var lastRes = await _client.SendAsync(lastReq);
                lastRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var raw = await lastRes.Content.ReadAsStringAsync();
                raw.Should().Contain("al menos un estudiante vinculado");
            }
        }

        [Fact]
        public async Task AddStudent_AdvancedStagesAndEdgeCases_SyncsPermissionsAndEnforcesAllGuards()
        {
            var seed = await SeedAsync();
            int pgStage3InscId;
            int empInscId;
            int rejectedInscId;
            int finalGlobalInscId;
            int nonStudentUserId;
            int inactiveStudentId;
            int freeStudentForPg3Id;
            int freeStudentForEmpId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var idType = ctx.Set<IdentificationType>().First(x => x.Code == "CC");
                var program = ctx.Set<AcademicProgram>().First(x => x.Code == "ING_SIS_INT");
                var studentRole = ctx.Set<Role>().First(x => x.Code == "STUDENT");

                var empModality = ctx.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.Emprendimiento)
                    ?? new Modality { Code = ModalityCodes.Emprendimiento, Name = "Emprendimiento", MaxStudents = 2, StatusRegister = true };
                if (empModality.Id == 0) ctx.Set<Modality>().Add(empModality);
                else empModality.MaxStudents = 2;

                var pgStage3 = new StageModality { IdModality = seed.PgModalityId, Code = StageModalityCodes.PgFaseProyectoInforme, Name = "Proyecto Final", StageOrder = 3, StatusRegister = true };
                ctx.Set<StageModality>().Add(pgStage3);
                await ctx.SaveChangesAsync();

                var empStage1 = new StageModality { IdModality = empModality.Id, Code = StageModalityCodes.EmpFasePropuesta, Name = "Propuesta Emp", StageOrder = 1, StatusRegister = true };
                ctx.Set<StageModality>().Add(empStage1);

                var existingCodes = ctx.Set<Permission>().Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var code in new[] { PermissionCodes.Emprendimiento.N1EM, PermissionCodes.Emprendimiento.N2EMR, PermissionCodes.Emprendimiento.N2EMC })
                {
                    if (!existingCodes.Contains(code))
                        ctx.Set<Permission>().Add(new Permission { Code = code, Description = code, StatusRegister = true });
                }

                var suffix = Guid.NewGuid().ToString("N")[..6];
                User MakeUser(string name, string prefix, bool active = true) => new()
                {
                    FirstName = name,
                    LastName = "Edge",
                    Email = $"{name.ToLowerInvariant()}.{suffix}@unicesar.edu.co",
                    Identification = prefix + suffix,
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = active
                };

                var nonStudent = MakeUser("NoEst", "310");
                var inactiveStudent = MakeUser("InactEst", "320", active: false);
                var freePg3 = MakeUser("FreePg3", "330");
                var freeEmp = MakeUser("FreeEmp", "340");
                ctx.Set<User>().AddRange(nonStudent, inactiveStudent, freePg3, freeEmp);
                await ctx.SaveChangesAsync();

                ctx.Set<UserRole>().AddRange(
                    new UserRole { IdUser = inactiveStudent.Id, IdRole = studentRole.Id, StatusRegister = true },
                    new UserRole { IdUser = freePg3.Id, IdRole = studentRole.Id, StatusRegister = true },
                    new UserRole { IdUser = freeEmp.Id, IdRole = studentRole.Id, StatusRegister = true });

                var pg3Im = new InscriptionModality { IdModality = seed.PgModalityId, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = pgStage3.Id, StatusRegister = true };
                var empIm = new InscriptionModality { IdModality = empModality.Id, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = empStage1.Id, StatusRegister = true };
                var rejIm = new InscriptionModality { IdModality = seed.PgModalityId, IdStateInscription = seed.RejectedStateId, IdAcademicPeriod = seed.ActivePeriodId, IsFinalRejection = true, StatusRegister = true };
                var finIm = new InscriptionModality { IdModality = seed.PgModalityId, IdStateInscription = seed.ApprovedStateId, IdAcademicPeriod = seed.ActivePeriodId, IdStageModality = seed.PgStage2Id, StatusRegister = true };
                ctx.Set<InscriptionModality>().AddRange(pg3Im, empIm, rejIm, finIm);
                await ctx.SaveChangesAsync();

                ctx.Set<PreliminaryProject>().Add(new PreliminaryProject
                {
                    Id = finIm.Id,
                    IdStateStage = seed.FinalOverallStateStageId,
                    StatusRegister = true
                });

                ctx.Set<UserInscriptionModality>().AddRange(
                    new UserInscriptionModality { IdInscriptionModality = rejIm.Id, IdUser = seed.Student1Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = rejIm.Id, IdUser = seed.Student2Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = finIm.Id, IdUser = seed.Student1Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = finIm.Id, IdUser = seed.Student2Id, IsConfirmed = true, StatusRegister = true });

                await ctx.SaveChangesAsync();

                pgStage3InscId = pg3Im.Id;
                empInscId = empIm.Id;
                rejectedInscId = rejIm.Id;
                finalGlobalInscId = finIm.Id;
                nonStudentUserId = nonStudent.Id;
                inactiveStudentId = inactiveStudent.Id;
                freeStudentForPg3Id = freePg3.Id;
                freeStudentForEmpId = freeEmp.Id;
            }

            // 1. PG en Fase 3 (Proyecto Final) -> agrega con IsConfirmed=true y sincroniza N1PG..N3PGCPR (sin N2PGSU)
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{pgStage3InscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = freeStudentForPg3Id }))
            {
                var res = await _client.SendAsync(req);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<InscriptionWithStudentsResponseDto>>();
                body!.Data!.Students.Should().Contain(s => s.IdUser == freeStudentForPg3Id && s.IsConfirmed);
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var perms = (from up in ctx.Set<UserPermission>()
                             join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                             where up.IdUser == freeStudentForPg3Id && up.StatusRegister
                             select p.Code).ToList();
                perms.Should().Contain(new[]
                {
                    PermissionCodes.ProyectoGrado.N1PG,
                    PermissionCodes.ProyectoGrado.N2PGP,
                    PermissionCodes.ProyectoGrado.N2PGA,
                    PermissionCodes.ProyectoGrado.N2PGPR,
                    PermissionCodes.ProyectoGrado.N3PGRPR,
                    PermissionCodes.ProyectoGrado.N3PGCPR
                });
                perms.Should().NotContain(PermissionCodes.ProyectoGrado.N2PGSU);
            }

            // 2. Emprendimiento -> sincroniza N1EM, N2EMR, N2EMC
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{empInscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = freeStudentForEmpId }))
            {
                (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var perms = (from up in ctx.Set<UserPermission>()
                             join p in ctx.Set<Permission>() on up.IdPermission equals p.Id
                             where up.IdUser == freeStudentForEmpId && up.StatusRegister
                             select p.Code).ToList();
                perms.Should().Contain(new[]
                {
                    PermissionCodes.Emprendimiento.N1EM,
                    PermissionCodes.Emprendimiento.N2EMR,
                    PermissionCodes.Emprendimiento.N2EMC
                });
            }

            // 3. Rechazar usuario sin rol STUDENT -> 400
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{pgStage3InscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = nonStudentUserId }))
            {
                (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 4. Rechazar estudiante inactivo -> 400
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{pgStage3InscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = inactiveStudentId }))
            {
                (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 5. Rechazar inscripción rechazada definitivamente -> 400
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{rejectedInscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = seed.Student3Id }))
            {
                (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 6. Rechazar inscripción en estado final global de modalidad -> 400 (tanto agregar como retirar)
            using (var req = CreateAuthorizedRequest(HttpMethod.Post, $"/api/Inscription/{finalGlobalInscId}/students", 10, PermissionCodes.ModalidadesGrado.N3MGPI, new AddStudentToInscriptionDto { UserId = seed.Student3Id }))
            {
                (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            using (var remRejReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{rejectedInscId}/students/{seed.Student2Id}", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                (await _client.SendAsync(remRejReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            using (var remFinReq = CreateAuthorizedRequest(HttpMethod.Delete, $"/api/Inscription/{finalGlobalInscId}/students/{seed.Student2Id}", 10, PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                (await _client.SendAsync(remFinReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }
    }
}
