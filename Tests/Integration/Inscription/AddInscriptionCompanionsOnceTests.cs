using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Responses;
using Application.Shared.Commands.InscriptionWithStudents.Handlers;
using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests.Integration.Inscription
{
    public class AddInscriptionCompanionsOnceTests : IntegrationTestBase
    {
        public AddInscriptionCompanionsOnceTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private sealed record CompanionTestSeed(
            int IdTypeId,
            int ActivePeriodId,
            int GroupModality3Id,
            int IndividualModalityId,
            int PendingStateId,
            int ApprovedStateId,
            User Creator,
            User Companion1,
            User Companion2,
            User Companion3,
            User BusyStudent);

        private async Task<CompanionTestSeed> SeedScenarioAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var idType = ctx.Set<IdentificationType>().FirstOrDefault(x => x.Code == "CC")
                ?? new IdentificationType { Code = "CC", Name = "Cedula", StatusRegister = true };
            if (idType.Id == 0) ctx.Set<IdentificationType>().Add(idType);

            var program = ctx.Set<AcademicProgram>().FirstOrDefault(x => x.Code == "ING_SIS_COMP")
                ?? new AcademicProgram { Code = "ING_SIS_COMP", Name = "Ingenieria Sistemas", StatusRegister = true };
            if (program.Id == 0) ctx.Set<AcademicProgram>().Add(program);

            var studentRole = ctx.Set<Role>().FirstOrDefault(x => x.Code == "STUDENT")
                ?? new Role { Code = "STUDENT", Name = "Estudiante", StatusRegister = true };
            if (studentRole.Id == 0) ctx.Set<Role>().Add(studentRole);

            var evalTypeInsc = ctx.Set<EvaluationType>().FirstOrDefault(x => x.Code == EvaluationTypeCodes.InscriptionModality)
                ?? new EvaluationType { Code = EvaluationTypeCodes.InscriptionModality, Name = "Observacion Inscripcion", StatusRegister = true };
            if (evalTypeInsc.Id == 0) ctx.Set<EvaluationType>().Add(evalTypeInsc);

            var pendingState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Pendiente)
                ?? new StateInscription { Code = StateInscriptionCodes.Pendiente, Name = "Pendiente", IsInitialState = true, IsFinalStateForStage = false, StatusRegister = true };
            if (pendingState.Id == 0) ctx.Set<StateInscription>().Add(pendingState);

            var approvedState = ctx.Set<StateInscription>().FirstOrDefault(x => x.Code == StateInscriptionCodes.Aprobado)
                ?? new StateInscription { Code = StateInscriptionCodes.Aprobado, Name = "Aprobado", IsInitialState = false, IsFinalStateForStage = true, StatusRegister = true };
            if (approvedState.Id == 0) ctx.Set<StateInscription>().Add(approvedState);

            var suffix = Guid.NewGuid().ToString("N")[..6];
            var period = new AcademicPeriod
            {
                Code = "2026-2-" + suffix,
                StartDate = DateTimeOffset.UtcNow.AddMonths(-1),
                EndDate = DateTimeOffset.UtcNow.AddMonths(4),
                StatusRegister = true
            };
            var groupModality3 = new Modality
            {
                Code = "MOD_GRP_" + suffix,
                Name = "Proyecto Grupal Max 3",
                RequiresApproval = true,
                MaxStudents = 3,
                StatusRegister = true
            };
            var individualModality = new Modality
            {
                Code = "MOD_IND_" + suffix,
                Name = "Modalidad Individual",
                RequiresApproval = true,
                MaxStudents = 1,
                StatusRegister = true
            };
            ctx.Set<AcademicPeriod>().Add(period);
            ctx.Set<Modality>().AddRange(groupModality3, individualModality);
            await ctx.SaveChangesAsync();

            User BuildStudent(string firstName)
            {
                var doc = Random.Shared.NextInt64(1_000_000_000L, 8_999_999_999L).ToString();
                return new User
                {
                    FirstName = firstName,
                    LastName = "Prueba",
                    Email = $"{firstName.ToLowerInvariant()}.{Guid.NewGuid():N}@unicesar.edu.co",
                    Identification = doc,
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
            }

            var creator = BuildStudent("Creador");
            var comp1 = BuildStudent("CompUno");
            var comp2 = BuildStudent("CompDos");
            var comp3 = BuildStudent("CompTres");
            var busy = BuildStudent("Ocupado");
            ctx.Set<User>().AddRange(creator, comp1, comp2, comp3, busy);
            await ctx.SaveChangesAsync();

            foreach (var u in new[] { creator, comp1, comp2, comp3, busy })
            {
                ctx.Set<UserRole>().Add(new UserRole
                {
                    IdUser = u.Id,
                    IdRole = studentRole.Id,
                    StatusRegister = true
                });
            }

            // BusyStudent ya tiene otra inscripción activa confirmada
            var busyIm = new InscriptionModality
            {
                IdModality = individualModality.Id,
                IdAcademicPeriod = period.Id,
                IdStateInscription = pendingState.Id,
                StatusRegister = true
            };
            ctx.Set<InscriptionModality>().Add(busyIm);
            await ctx.SaveChangesAsync();
            ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
            {
                IdInscriptionModality = busyIm.Id,
                IdUser = busy.Id,
                IsConfirmed = true,
                StatusRegister = true
            });
            await ctx.SaveChangesAsync();

            return new CompanionTestSeed(
                idType.Id,
                period.Id,
                groupModality3.Id,
                individualModality.Id,
                pendingState.Id,
                approvedState.Id,
                creator,
                comp1,
                comp2,
                comp3,
                busy);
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

        [Fact]
        public async Task AddCompanionsOnce_ValidSingleEdit_AddsPendingCompanionMarksUsedAndBlocksSecondEdit()
        {
            var seed = await SeedScenarioAsync();
            int inscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.GroupModality3Id,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStateInscription = seed.PendingStateId,
                    IdUserCreatedAt = seed.Creator.Id,
                    OperationRegister = "INSERT",
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;

                ctx.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = seed.Creator.Id,
                    IsConfirmed = true,
                    StatusRegister = true,
                    OperationRegister = "INSERT"
                });
                await ctx.SaveChangesAsync();
            }

            // 1. Consultar por usuario antes de editar: CanAddCompanions = true, HasUsedCompanionEdit = false, MaxStudents = 3
            using (var byUserReq = CreateAuthorizedRequest(
                HttpMethod.Get,
                $"/api/Inscription/ByUser/{seed.Creator.Id}",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGC))
            {
                var byUserRes = await _client.SendAsync(byUserReq);
                byUserRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var byUserBody = await byUserRes.Content.ReadFromJsonAsync<ApiResponse<List<InscriptionWithStudentsResponseDto>>>();
                var item = byUserBody!.Data!.Single(x => x.InscriptionModality.Id == inscriptionId);
                item.MaxStudents.Should().Be(3);
                item.HasUsedCompanionEdit.Should().BeFalse();
                item.CanAddCompanions.Should().BeTrue();
            }

            // 2. Ejecutar la edición única agregando 1 compañero (aún quedaría 1 cupo libre de 3, pero la edición única se consume)
            using (var addReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{inscriptionId}/companions",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion1.Identification! }
                    }
                }))
            {
                var addRes = await _client.SendAsync(addReq);
                addRes.StatusCode.Should().Be(HttpStatusCode.OK);
                var addBody = await addRes.Content.ReadFromJsonAsync<ApiResponse<InscriptionWithStudentsResponseDto>>();
                addBody!.Data!.Students.Should().HaveCount(2);
                addBody.Data.Students.Single(s => s.IdUser == seed.Companion1.Id).IsConfirmed.Should().BeFalse();
                addBody.Data.HasUsedCompanionEdit.Should().BeTrue();
                addBody.Data.CanAddCompanions.Should().BeFalse();
            }

            // 3. Intentar una segunda edición (incluso habiendo cupo 2/3) debe ser bloqueado por regla de UNA SOLA VEZ
            using (var secondReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{inscriptionId}/companions",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion2.Identification! }
                    }
                }))
            {
                var secondRes = await _client.SendAsync(secondReq);
                secondRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var errBody = await secondRes.Content.ReadFromJsonAsync<ApiResponse<object>>();
                errBody!.Errors.Should().Contain(e => e.Contains("una única vez"));
            }

            // 4. Verificar auditoría en Evaluation
            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var eval = ctx.Set<Evaluation>().SingleOrDefault(e =>
                    e.EntityType == nameof(InscriptionModality) &&
                    e.EntityId == inscriptionId &&
                    e.Result == AddInscriptionCompanionsOnceCommandHandler.CompanionsAddedOnceOperation);
                eval.Should().NotBeNull();
            }
        }

        [Fact]
        public async Task AddCompanionsOnce_ReactivatesPreviouslyRejectedCompanionWithoutUniqueViolation()
        {
            var seed = await SeedScenarioAsync();
            int inscriptionId;
            int originalLinkId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var im = new InscriptionModality
                {
                    IdModality = seed.GroupModality3Id,
                    IdAcademicPeriod = seed.ActivePeriodId,
                    IdStateInscription = seed.PendingStateId,
                    IdUserCreatedAt = seed.Creator.Id,
                    OperationRegister = "INSERT",
                    StatusRegister = true
                };
                ctx.Set<InscriptionModality>().Add(im);
                await ctx.SaveChangesAsync();
                inscriptionId = im.Id;

                var creatorLink = new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = seed.Creator.Id,
                    IsConfirmed = true,
                    StatusRegister = true,
                    OperationRegister = "INSERT"
                };
                var rejectedLink = new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionId,
                    IdUser = seed.Companion1.Id,
                    IsConfirmed = false,
                    StatusRegister = false,
                    OperationRegister = "REJECTED_BY_COSTUDENT"
                };
                ctx.Set<UserInscriptionModality>().AddRange(creatorLink, rejectedLink);
                await ctx.SaveChangesAsync();
                originalLinkId = rejectedLink.Id;
            }

            using var addReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{inscriptionId}/companions",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGR,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion1.Identification! },
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion2.Identification! }
                    }
                });

            var res = await _client.SendAsync(addReq);
            res.StatusCode.Should().Be(HttpStatusCode.OK);

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var comp1Links = ctx.Set<UserInscriptionModality>()
                    .Where(x => x.IdInscriptionModality == inscriptionId && x.IdUser == seed.Companion1.Id)
                    .ToList();
                comp1Links.Should().ContainSingle();
                comp1Links[0].Id.Should().Be(originalLinkId);
                comp1Links[0].StatusRegister.Should().BeTrue();
                comp1Links[0].IsConfirmed.Should().BeFalse();
            }
        }

        [Fact]
        public async Task AddCompanionsOnce_EnforcesMaxStudentsAuthorizationStateAndActiveInscriptionValidations()
        {
            var seed = await SeedScenarioAsync();
            int groupInscriptionId;
            int individualInscriptionId;
            int approvedInscriptionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var imGroup = new InscriptionModality { IdModality = seed.GroupModality3Id, IdAcademicPeriod = seed.ActivePeriodId, IdStateInscription = seed.PendingStateId, StatusRegister = true };
                var imInd = new InscriptionModality { IdModality = seed.IndividualModalityId, IdAcademicPeriod = seed.ActivePeriodId, IdStateInscription = seed.PendingStateId, StatusRegister = true };
                var imApproved = new InscriptionModality { IdModality = seed.GroupModality3Id, IdAcademicPeriod = seed.ActivePeriodId, IdStateInscription = seed.ApprovedStateId, StatusRegister = true };
                ctx.Set<InscriptionModality>().AddRange(imGroup, imInd, imApproved);
                await ctx.SaveChangesAsync();

                groupInscriptionId = imGroup.Id;
                individualInscriptionId = imInd.Id;
                approvedInscriptionId = imApproved.Id;

                ctx.Set<UserInscriptionModality>().AddRange(
                    new UserInscriptionModality { IdInscriptionModality = groupInscriptionId, IdUser = seed.Creator.Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = groupInscriptionId, IdUser = seed.Companion1.Id, IsConfirmed = false, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = individualInscriptionId, IdUser = seed.Companion2.Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = approvedInscriptionId, IdUser = seed.Companion3.Id, IsConfirmed = true, StatusRegister = true });
                await ctx.SaveChangesAsync();
            }

            // A) Invitado NO confirmado (Companion1) o tercero ajeno intenta editar -> 403 Forbidden
            using (var unconfirmedReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{groupInscriptionId}/companions",
                seed.Companion1.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion2.Identification! }
                    }
                }))
            {
                var unconfirmedRes = await _client.SendAsync(unconfirmedReq);
                unconfirmedRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // B) Excede MaxStudents (hay 2 activos en modalidad Max 3, intenta agregar 2 más = 4 > 3) -> 400
            using (var overflowReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{groupInscriptionId}/companions",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion2.Identification! },
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion3.Identification! }
                    }
                }))
            {
                var overflowRes = await _client.SendAsync(overflowReq);
                overflowRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // C) Modalidad individual (MaxStudents = 1) -> 400
            using (var indReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{individualInscriptionId}/companions",
                seed.Companion2.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion1.Identification! }
                    }
                }))
            {
                var indRes = await _client.SendAsync(indReq);
                indRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // D) Inscripción ya APROBADA -> 400
            using (var appReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{approvedInscriptionId}/companions",
                seed.Companion3.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.Companion1.Identification! }
                    }
                }))
            {
                var appRes = await _client.SendAsync(appReq);
                appRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // E) Compañero que ya tiene otra inscripción activa confirmada (BusyStudent) -> 400
            using (var busyReq = CreateAuthorizedRequest(
                HttpMethod.Post,
                $"/api/Inscription/{groupInscriptionId}/companions",
                seed.Creator.Id,
                PermissionCodes.ModalidadesGrado.N2MGC,
                new AddInscriptionCompanionsDto
                {
                    Students = new List<UserInscriptionModalityCreateDto>
                    {
                        new() { IdIdentificationType = seed.IdTypeId, Identification = seed.BusyStudent.Identification! }
                    }
                }))
            {
                var busyRes = await _client.SendAsync(busyReq);
                busyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
        }
    }
}
