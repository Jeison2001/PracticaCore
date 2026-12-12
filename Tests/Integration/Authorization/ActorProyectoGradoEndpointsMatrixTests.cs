using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Responses;
using Application.Shared.DTOs;
using Application.Shared.DTOs.Documents;
using Application.Shared.DTOs.PreliminaryProjects;
using Application.Shared.DTOs.ProjectFinals;
using Application.Shared.DTOs.ProjectPresentations;
using Application.Shared.DTOs.Proposals;
using Application.Shared.DTOs.TeachingAssignments;
using Domain.Common;
using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Services.Storage;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Tests.Integration.Utilities;
using Xunit;

namespace Tests.Integration.Authorization
{
    public class ActorProyectoGradoEndpointsMatrixTests
    {
        private const int Student101Id = 101;
        private const int Student102Id = 102;
        private const int Teacher201Id = 201;
        private const int Teacher202Id = 202;
        private const int Teacher203Id = 203;

        private sealed record SeededMatrixScenario(
            int InscriptionAId,
            int InscriptionBId,
            int DirectorCargoId,
            int JuradoCargoId,
            int Assignment202Id,
            int PropRadicadaStateId,
            int ResearchLineId,
            int ResearchSubLineId,
            string ProposalAObservation);

        private static HttpRequestMessage CreateRequest(
            HttpMethod method,
            string url,
            int userId,
            params string[] permissions)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.Add("X-Test-UserId", userId.ToString());
            request.Headers.Add(
                "X-Test-Permissions",
                permissions.Length == 0 ? "NONE" : string.Join(",", permissions));
            return request;
        }

        private static async Task<SeededMatrixScenario> SeedScenarioAsync(
            WebApplicationFactory<Program> factory,
            string proposalAStateCode = StateStageCodes.PropRadicada)
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            SeedingUtilities.SeedCatalogs(context);

            var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];

            var idType = new IdentificationType
            {
                Code = $"CC_{uniqueSuffix}",
                Name = "Cédula de Ciudadanía",
                Description = "Documento",
                StatusRegister = true
            };
            var faculty = new Faculty
            {
                Code = $"ING_{uniqueSuffix}",
                Name = "Facultad de Ingeniería",
                StatusRegister = true
            };
            var program = new AcademicProgram
            {
                Code = $"SIS_{uniqueSuffix}",
                Name = "Ingeniería de Sistemas",
                Faculty = faculty,
                StatusRegister = true
            };
            var period = new AcademicPeriod
            {
                Code = $"2026-1-{uniqueSuffix}",
                StartDate = DateTime.UtcNow.AddMonths(-1),
                EndDate = DateTime.UtcNow.AddMonths(5),
                StatusRegister = true
            };

            context.Set<IdentificationType>().Add(idType);
            context.Set<Faculty>().Add(faculty);
            context.Set<AcademicProgram>().Add(program);
            context.Set<AcademicPeriod>().Add(period);
            await context.SaveChangesAsync();

            var users = new[]
            {
                new User
                {
                    Id = Student101Id,
                    FirstName = "Estudiante",
                    LastName = "Uno",
                    Email = $"est101_{uniqueSuffix}@unicesar.edu.co",
                    Identification = $"101{uniqueSuffix}",
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                },
                new User
                {
                    Id = Student102Id,
                    FirstName = "Estudiante",
                    LastName = "Dos",
                    Email = $"est102_{uniqueSuffix}@unicesar.edu.co",
                    Identification = $"102{uniqueSuffix}",
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                },
                new User
                {
                    Id = Teacher201Id,
                    FirstName = "Docente",
                    LastName = "Confirmado",
                    Email = $"doc201_{uniqueSuffix}@unicesar.edu.co",
                    Identification = $"201{uniqueSuffix}",
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                },
                new User
                {
                    Id = Teacher202Id,
                    FirstName = "Docente",
                    LastName = "Preseleccionado",
                    Email = $"doc202_{uniqueSuffix}@unicesar.edu.co",
                    Identification = $"202{uniqueSuffix}",
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                },
                new User
                {
                    Id = Teacher203Id,
                    FirstName = "Docente",
                    LastName = "Ajeno",
                    Email = $"doc203_{uniqueSuffix}@unicesar.edu.co",
                    Identification = $"203{uniqueSuffix}",
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                }
            };
            context.Set<User>().AddRange(users);

            var directorCargo = new TypeTeachingAssignment
            {
                Code = "DIRECTOR",
                Name = "Director",
                Description = "Director de Proyecto de Grado",
                MaxAssignments = 5,
                StatusRegister = true
            };
            var juradoCargo = new TypeTeachingAssignment
            {
                Code = "JURADO_EVALUADOR",
                Name = "Jurado Evaluador",
                Description = "Jurado Evaluador",
                MaxAssignments = 5,
                StatusRegister = true
            };
            context.Set<TypeTeachingAssignment>().AddRange(directorCargo, juradoCargo);

            var researchLine = new ResearchLine
            {
                Name = $"Línea IA {uniqueSuffix}",
                Description = "Inteligencia Artificial",
                StatusRegister = true
            };
            context.Set<ResearchLine>().Add(researchLine);
            await context.SaveChangesAsync();

            var researchSubLine = new ResearchSubLine
            {
                Name = $"Sublínea NLP {uniqueSuffix}",
                Description = "Procesamiento de Lenguaje",
                IdResearchLine = researchLine.Id,
                StatusRegister = true
            };
            context.Set<ResearchSubLine>().Add(researchSubLine);

            foreach (var teacherId in new[] { Teacher201Id, Teacher202Id, Teacher203Id })
            {
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacherId,
                    IdTypeTeachingAssignment = directorCargo.Id,
                    StatusRegister = true
                });
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacherId,
                    IdTypeTeachingAssignment = juradoCargo.Id,
                    StatusRegister = true
                });
            }
            await context.SaveChangesAsync();

            var modality = context.Set<Modality>().First(m => m.Code == ModalityCodes.ProyectoGrado);
            var approvedState = context.Set<StateInscription>().First(s => s.Code == StateInscriptionCodes.Aprobado);
            var stageSust = context.Set<StageModality>().First(s => s.Code == StageModalityCodes.PgFaseSustentacion);

            var propRadicadaState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PropRadicada);
            var propAState = context.Set<StateStage>().First(s => s.Code == proposalAStateCode);
            var apEnEvalState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApEnEvaluacion);
            var apPendAsigState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApRadicadoPendAsigEval);
            var pfEnEvalState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PfinfRadicadoEnEvaluacion);
            var sustProgramadaState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.SustProgramada);
            var sustPendienteState = context.Set<StateStage>().First(s => s.Code == StateStageCodes.SustPendienteProgramacion);

            var inscriptionA = new InscriptionModality
            {
                IdModality = modality.Id,
                IdStateInscription = approvedState.Id,
                IdAcademicPeriod = period.Id,
                IdStageModality = stageSust.Id,
                Observations = $"Inscripción A {uniqueSuffix}",
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var inscriptionB = new InscriptionModality
            {
                IdModality = modality.Id,
                IdStateInscription = approvedState.Id,
                IdAcademicPeriod = period.Id,
                IdStageModality = stageSust.Id,
                Observations = $"Inscripción B {uniqueSuffix}",
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            context.Set<InscriptionModality>().AddRange(inscriptionA, inscriptionB);
            await context.SaveChangesAsync();

            context.Set<UserInscriptionModality>().AddRange(
                new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionA.Id,
                    IdUser = Student101Id,
                    StatusRegister = true
                },
                new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionB.Id,
                    IdUser = Student102Id,
                    StatusRegister = true
                });

            const string proposalAObservation = "Corregir metodología y alcance";
            context.Set<Proposal>().AddRange(
                new Proposal
                {
                    Id = inscriptionA.Id,
                    Title = $"Propuesta A {uniqueSuffix}",
                    Description = "Descripción Propuesta A",
                    Observation = proposalAObservation,
                    GeneralObjective = "Objetivo A",
                    SpecificObjectives = new List<string> { "Obj A1" },
                    IdResearchLine = researchLine.Id,
                    IdResearchSubLine = researchSubLine.Id,
                    IdStateStage = propAState.Id,
                    StatusRegister = true
                },
                new Proposal
                {
                    Id = inscriptionB.Id,
                    Title = $"Propuesta B {uniqueSuffix}",
                    Description = "Descripción Propuesta B",
                    Observation = "Sin observaciones",
                    GeneralObjective = "Objetivo B",
                    SpecificObjectives = new List<string> { "Obj B1" },
                    IdResearchLine = researchLine.Id,
                    IdResearchSubLine = researchSubLine.Id,
                    IdStateStage = propRadicadaState.Id,
                    StatusRegister = true
                });

            context.Set<PreliminaryProject>().AddRange(
                new PreliminaryProject
                {
                    Id = inscriptionA.Id,
                    IdStateStage = apEnEvalState.Id,
                    Observations = "Anteproyecto A en evaluación",
                    StatusRegister = true
                },
                new PreliminaryProject
                {
                    Id = inscriptionB.Id,
                    IdStateStage = apPendAsigState.Id,
                    Observations = "Anteproyecto B pendiente asignación",
                    StatusRegister = true
                });

            context.Set<ProjectFinal>().AddRange(
                new ProjectFinal
                {
                    Id = inscriptionA.Id,
                    IdStateStage = pfEnEvalState.Id,
                    Observations = "Proyecto Final A",
                    StatusRegister = true
                },
                new ProjectFinal
                {
                    Id = inscriptionB.Id,
                    IdStateStage = pfEnEvalState.Id,
                    Observations = "Proyecto Final B",
                    StatusRegister = true
                });

            context.Set<ProjectPresentation>().AddRange(
                new ProjectPresentation
                {
                    Id = inscriptionA.Id,
                    IdStateStage = sustProgramadaState.Id,
                    AttemptNumber = 1,
                    ScheduledDateTime = DateTimeOffset.UtcNow.AddDays(5),
                    PresentationModality = "PRESENCIAL",
                    LocationOrLink = "Auditorio Principal",
                    Observations = "Sustentación A",
                    StatusRegister = true,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                new ProjectPresentation
                {
                    Id = inscriptionB.Id,
                    IdStateStage = sustPendienteState.Id,
                    AttemptNumber = 1,
                    Observations = "Sustentación B",
                    StatusRegister = true,
                    CreatedAt = DateTimeOffset.UtcNow
                });

            var assignment201 = new TeachingAssignment
            {
                IdInscriptionModality = inscriptionA.Id,
                IdTeacher = Teacher201Id,
                IdTypeTeachingAssignment = directorCargo.Id,
                IsConfirmed = true,
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var assignment202 = new TeachingAssignment
            {
                IdInscriptionModality = inscriptionA.Id,
                IdTeacher = Teacher202Id,
                IdTypeTeachingAssignment = directorCargo.Id,
                IsConfirmed = false,
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var assignment203 = new TeachingAssignment
            {
                IdInscriptionModality = inscriptionB.Id,
                IdTeacher = Teacher203Id,
                IdTypeTeachingAssignment = directorCargo.Id,
                IsConfirmed = true,
                StatusRegister = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            context.Set<TeachingAssignment>().AddRange(assignment201, assignment202, assignment203);

            await context.SaveChangesAsync();

            return new SeededMatrixScenario(
                inscriptionA.Id,
                inscriptionB.Id,
                directorCargo.Id,
                juradoCargo.Id,
                assignment202.Id,
                propRadicadaState.Id,
                researchLine.Id,
                researchSubLine.Id,
                proposalAObservation);
        }

        [Fact]
        public async Task Teacher201Confirmed_Vs_Teacher202Unconfirmed_OnByTeacherEndpoints_ReturnsExpectedProjectsAndTeachers()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            // 1. Proposal/ByTeacher
            using (var req201 = CreateRequest(HttpMethod.Get, $"/api/Proposal/ByTeacher/{Teacher201Id}?PageNumber=1&PageSize=10", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPPC))
            using (var req202 = CreateRequest(HttpMethod.Get, $"/api/Proposal/ByTeacher/{Teacher202Id}?PageNumber=1&PageSize=10", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPPC))
            {
                var resp201 = await client.SendAsync(req201);
                var resp202 = await client.SendAsync(req202);

                resp201.StatusCode.Should().Be(HttpStatusCode.OK);
                resp202.StatusCode.Should().Be(HttpStatusCode.OK);

                var body201 = await resp201.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();
                var body202 = await resp202.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();

                body201!.Data!.Items.Should().ContainSingle(x => x.Proposal.Id == scenario.InscriptionAId);
                var item201 = body201.Data.Items.Single();
                item201.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                item201.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                item201.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                body202!.Data!.Items.Should().BeEmpty();
            }

            // 2. PreliminaryProject/ByTeacher
            using (var req201 = CreateRequest(HttpMethod.Get, $"/api/PreliminaryProject/ByTeacher/{Teacher201Id}?PageNumber=1&PageSize=10", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            using (var req202 = CreateRequest(HttpMethod.Get, $"/api/PreliminaryProject/ByTeacher/{Teacher202Id}?PageNumber=1&PageSize=10", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                var resp201 = await client.SendAsync(req201);
                var resp202 = await client.SendAsync(req202);

                resp201.StatusCode.Should().Be(HttpStatusCode.OK);
                resp202.StatusCode.Should().Be(HttpStatusCode.OK);

                var body201 = await resp201.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<PreliminaryProjectWithDetailsResponseDto>>>();
                var body202 = await resp202.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<PreliminaryProjectWithDetailsResponseDto>>>();

                body201!.Data!.Items.Should().ContainSingle(x => x.PreliminaryProject.Id == scenario.InscriptionAId);
                var item201 = body201.Data.Items.Single();
                item201.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                item201.Proposal.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                item201.Proposal.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                body202!.Data!.Items.Should().BeEmpty();
            }

            // 3. ProjectFinal/ByTeacher
            using (var req201 = CreateRequest(HttpMethod.Get, $"/api/ProjectFinal/ByTeacher/{Teacher201Id}?PageNumber=1&PageSize=10", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPPRR))
            using (var req202 = CreateRequest(HttpMethod.Get, $"/api/ProjectFinal/ByTeacher/{Teacher202Id}?PageNumber=1&PageSize=10", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPPRR))
            {
                var resp201 = await client.SendAsync(req201);
                var resp202 = await client.SendAsync(req202);

                resp201.StatusCode.Should().Be(HttpStatusCode.OK);
                resp202.StatusCode.Should().Be(HttpStatusCode.OK);

                var body201 = await resp201.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectFinalWithDetailsResponseDto>>>();
                var body202 = await resp202.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectFinalWithDetailsResponseDto>>>();

                body201!.Data!.Items.Should().ContainSingle(x => x.ProjectFinal.Id == scenario.InscriptionAId);
                var item201 = body201.Data.Items.Single();
                item201.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                item201.Proposal.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                item201.Proposal.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                body202!.Data!.Items.Should().BeEmpty();
            }

            // 4. ProjectPresentation/ByTeacher
            using (var req201 = CreateRequest(HttpMethod.Get, $"/api/ProjectPresentation/ByTeacher/{Teacher201Id}?PageNumber=1&PageSize=10", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            using (var req202 = CreateRequest(HttpMethod.Get, $"/api/ProjectPresentation/ByTeacher/{Teacher202Id}?PageNumber=1&PageSize=10", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                var resp201 = await client.SendAsync(req201);
                var resp202 = await client.SendAsync(req202);

                resp201.StatusCode.Should().Be(HttpStatusCode.OK);
                resp202.StatusCode.Should().Be(HttpStatusCode.OK);

                var body201 = await resp201.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectPresentationWithDetailsResponseDto>>>();
                var body202 = await resp202.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectPresentationWithDetailsResponseDto>>>();

                body201!.Data!.Items.Should().ContainSingle(x => x.ProjectPresentation.Id == scenario.InscriptionAId);
                var item201 = body201.Data.Items.Single();
                item201.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                item201.Teachers!.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                item201.Teachers!.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                body202!.Data!.Items.Should().BeEmpty();
            }

            // 5. TeachingAssignment/ByTeacher
            using (var req201 = CreateRequest(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacher/{Teacher201Id}", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPPC))
            using (var req202 = CreateRequest(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacher/{Teacher202Id}", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPPC))
            {
                var resp201 = await client.SendAsync(req201);
                var resp202 = await client.SendAsync(req202);

                resp201.StatusCode.Should().Be(HttpStatusCode.OK);
                resp202.StatusCode.Should().Be(HttpStatusCode.OK);

                var body201 = await resp201.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();
                var body202 = await resp202.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();

                body201!.Data.Should().ContainSingle();
                body201.Data!.Single().Assignments.Should().ContainSingle(a => a.IdInscriptionModality == scenario.InscriptionAId);
                body202!.Data.Should().BeEmpty();
            }
        }

        [Fact]
        public async Task Teacher201_CrossTeacherByTeacher_AndReviewOnlyGetAll_ReturnForbidden()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            await SeedScenarioAsync(factory);

            // Anti-IDOR en TeachingAssignment/ByTeacher/{idTeacher}
            using var crossTeacherReq = CreateRequest(
                HttpMethod.Get,
                $"/api/TeachingAssignment/ByTeacher/{Teacher202Id}",
                Teacher201Id,
                PermissionCodes.ProyectoGrado.N4PGPPC);
            var crossTeacherResp = await client.SendAsync(crossTeacherReq);
            crossTeacherResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // Docente con solo permisos de revisión/consulta recibe 403 en /GetAll de las 4 fases
            var reviewPermissions = new[]
            {
                PermissionCodes.ProyectoGrado.N4PGPPC,
                PermissionCodes.ProyectoGrado.N4PGPAR,
                PermissionCodes.ProyectoGrado.N4PGPPRR,
                PermissionCodes.ProyectoGrado.N4PGPSR
            };

            foreach (var endpoint in new[]
            {
                "/api/Proposal/GetAll?PageNumber=1&PageSize=10",
                "/api/PreliminaryProject/GetAll?PageNumber=1&PageSize=10",
                "/api/ProjectFinal/GetAll?PageNumber=1&PageSize=10",
                "/api/ProjectPresentation/GetAll?PageNumber=1&PageSize=10"
            })
            {
                using var req = CreateRequest(HttpMethod.Get, endpoint, Teacher201Id, reviewPermissions);
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }
        }

        [Fact]
        public async Task Committee_GetAll_OnAllFourPhases_ReturnsBothInscriptionsWithStudentsAndConfirmedTeachers()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            var committeePermissions = new[]
            {
                PermissionCodes.ProyectoGrado.N4PGPPG,
                PermissionCodes.ProyectoGrado.N4PGPAG,
                PermissionCodes.ProyectoGrado.N4PGPPRG,
                PermissionCodes.ProyectoGrado.N4PGPSG
            };

            // Proposal/GetAll
            using (var req = CreateRequest(HttpMethod.Get, "/api/Proposal/GetAll?PageNumber=1&PageSize=10", 1, committeePermissions))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();
                var items = body!.Data!.Items.ToList();
                items.Should().HaveCount(2);

                var itemA = items.Single(x => x.Proposal.Id == scenario.InscriptionAId);
                itemA.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                itemA.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                itemA.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                var itemB = items.Single(x => x.Proposal.Id == scenario.InscriptionBId);
                itemB.Students.Should().ContainSingle(s => s.IdUser == Student102Id);
                itemB.Teachers.Should().ContainSingle(t => t.IdTeacher == Teacher203Id && t.IsConfirmed);
            }

            // PreliminaryProject/GetAll
            using (var req = CreateRequest(HttpMethod.Get, "/api/PreliminaryProject/GetAll?PageNumber=1&PageSize=10", 1, committeePermissions))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<PreliminaryProjectWithDetailsResponseDto>>>();
                var items = body!.Data!.Items.ToList();
                items.Should().HaveCount(2);

                var itemA = items.Single(x => x.PreliminaryProject.Id == scenario.InscriptionAId);
                itemA.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                itemA.Proposal.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                itemA.Proposal.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                var itemB = items.Single(x => x.PreliminaryProject.Id == scenario.InscriptionBId);
                itemB.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student102Id);
                itemB.Proposal.Teachers.Should().ContainSingle(t => t.IdTeacher == Teacher203Id && t.IsConfirmed);
            }

            // ProjectFinal/GetAll
            using (var req = CreateRequest(HttpMethod.Get, "/api/ProjectFinal/GetAll?PageNumber=1&PageSize=10", 1, committeePermissions))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectFinalWithDetailsResponseDto>>>();
                var items = body!.Data!.Items.ToList();
                items.Should().HaveCount(2);

                var itemA = items.Single(x => x.ProjectFinal.Id == scenario.InscriptionAId);
                itemA.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                itemA.Proposal.Teachers.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                itemA.Proposal.Teachers.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                var itemB = items.Single(x => x.ProjectFinal.Id == scenario.InscriptionBId);
                itemB.Proposal.Students.Should().ContainSingle(s => s.IdUser == Student102Id);
                itemB.Proposal.Teachers.Should().ContainSingle(t => t.IdTeacher == Teacher203Id && t.IsConfirmed);
            }

            // ProjectPresentation/GetAll
            using (var req = CreateRequest(HttpMethod.Get, "/api/ProjectPresentation/GetAll?PageNumber=1&PageSize=10", 1, committeePermissions))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectPresentationWithDetailsResponseDto>>>();
                var items = body!.Data!.Items.ToList();
                items.Should().HaveCount(2);

                var itemA = items.Single(x => x.ProjectPresentation.Id == scenario.InscriptionAId);
                itemA.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
                itemA.Teachers!.Where(t => t.IsConfirmed).Should().ContainSingle(t => t.IdTeacher == Teacher201Id);
                itemA.Teachers!.Where(t => t.IsConfirmed).Should().NotContain(t => t.IdTeacher == Teacher202Id);

                var itemB = items.Single(x => x.ProjectPresentation.Id == scenario.InscriptionBId);
                itemB.Students.Should().ContainSingle(s => s.IdUser == Student102Id);
                itemB.Teachers.Should().ContainSingle(t => t.IdTeacher == Teacher203Id && t.IsConfirmed);
            }
        }

        [Fact]
        public async Task Committee_GetAll_TeacherFilter_IncludesUnconfirmedInProposal_ExcludesInSubsequentPhases()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            var committeePermissions = new[]
            {
                PermissionCodes.ProyectoGrado.N4PGPPG,
                PermissionCodes.ProyectoGrado.N4PGPAG,
                PermissionCodes.ProyectoGrado.N4PGPPRG,
                PermissionCodes.ProyectoGrado.N4PGPSG
            };

            var filterPairs = new[]
            {
                ("filters[TeacherName@like]=Confirmado", "filters[TeacherName@like]=Preseleccionado"),
                ($"filters[TeacherId@eq]={Teacher201Id}", $"filters[TeacherId@eq]={Teacher202Id}"),
                ("filters[TeacherEmail@like]=doc201", "filters[TeacherEmail@like]=doc202")
            };

            foreach (var (confirmedQuery, unconfirmedQuery) in filterPairs)
            {
                // Propuesta: incluye InscriptionA tanto para docente confirmado (201) como preseleccionado (202)
                using (var reqConfirmed = CreateRequest(HttpMethod.Get, $"/api/Proposal/GetAll?PageNumber=1&PageSize=10&{confirmedQuery}", 1, committeePermissions))
                using (var reqUnconfirmed = CreateRequest(HttpMethod.Get, $"/api/Proposal/GetAll?PageNumber=1&PageSize=10&{unconfirmedQuery}", 1, committeePermissions))
                {
                    var respConfirmed = await client.SendAsync(reqConfirmed);
                    var respUnconfirmed = await client.SendAsync(reqUnconfirmed);
                    respConfirmed.StatusCode.Should().Be(HttpStatusCode.OK);
                    respUnconfirmed.StatusCode.Should().Be(HttpStatusCode.OK);

                    var bodyConfirmed = await respConfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();
                    var bodyUnconfirmed = await respUnconfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();

                    bodyConfirmed!.Data!.Items.Should().ContainSingle(x => x.Proposal.Id == scenario.InscriptionAId);
                    bodyUnconfirmed!.Data!.Items.Should().ContainSingle(x => x.Proposal.Id == scenario.InscriptionAId);
                    bodyUnconfirmed.Data.Items.Single().Teachers.Should().ContainSingle(t => t.IdTeacher == Teacher202Id && !t.IsConfirmed);
                }

                // Anteproyecto: incluye 201 (IsConfirmed = true) y excluye 202 (IsConfirmed = false)
                using (var reqConfirmed = CreateRequest(HttpMethod.Get, $"/api/PreliminaryProject/GetAll?PageNumber=1&PageSize=10&{confirmedQuery}", 1, committeePermissions))
                using (var reqUnconfirmed = CreateRequest(HttpMethod.Get, $"/api/PreliminaryProject/GetAll?PageNumber=1&PageSize=10&{unconfirmedQuery}", 1, committeePermissions))
                {
                    var respConfirmed = await client.SendAsync(reqConfirmed);
                    var respUnconfirmed = await client.SendAsync(reqUnconfirmed);
                    respConfirmed.StatusCode.Should().Be(HttpStatusCode.OK);
                    respUnconfirmed.StatusCode.Should().Be(HttpStatusCode.OK);

                    var bodyConfirmed = await respConfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<PreliminaryProjectWithDetailsResponseDto>>>();
                    var bodyUnconfirmed = await respUnconfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<PreliminaryProjectWithDetailsResponseDto>>>();

                    bodyConfirmed!.Data!.Items.Should().ContainSingle(x => x.PreliminaryProject.Id == scenario.InscriptionAId);
                    bodyUnconfirmed!.Data!.Items.Should().BeEmpty();
                }

                // Proyecto Final: incluye 201 (IsConfirmed = true) y excluye 202 (IsConfirmed = false)
                using (var reqConfirmed = CreateRequest(HttpMethod.Get, $"/api/ProjectFinal/GetAll?PageNumber=1&PageSize=10&{confirmedQuery}", 1, committeePermissions))
                using (var reqUnconfirmed = CreateRequest(HttpMethod.Get, $"/api/ProjectFinal/GetAll?PageNumber=1&PageSize=10&{unconfirmedQuery}", 1, committeePermissions))
                {
                    var respConfirmed = await client.SendAsync(reqConfirmed);
                    var respUnconfirmed = await client.SendAsync(reqUnconfirmed);
                    respConfirmed.StatusCode.Should().Be(HttpStatusCode.OK);
                    respUnconfirmed.StatusCode.Should().Be(HttpStatusCode.OK);

                    var bodyConfirmed = await respConfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectFinalWithDetailsResponseDto>>>();
                    var bodyUnconfirmed = await respUnconfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectFinalWithDetailsResponseDto>>>();

                    bodyConfirmed!.Data!.Items.Should().ContainSingle(x => x.ProjectFinal.Id == scenario.InscriptionAId);
                    bodyUnconfirmed!.Data!.Items.Should().BeEmpty();
                }

                // Sustentación: incluye 201 (IsConfirmed = true) y excluye 202 (IsConfirmed = false)
                using (var reqConfirmed = CreateRequest(HttpMethod.Get, $"/api/ProjectPresentation/GetAll?PageNumber=1&PageSize=10&{confirmedQuery}", 1, committeePermissions))
                using (var reqUnconfirmed = CreateRequest(HttpMethod.Get, $"/api/ProjectPresentation/GetAll?PageNumber=1&PageSize=10&{unconfirmedQuery}", 1, committeePermissions))
                {
                    var respConfirmed = await client.SendAsync(reqConfirmed);
                    var respUnconfirmed = await client.SendAsync(reqUnconfirmed);
                    respConfirmed.StatusCode.Should().Be(HttpStatusCode.OK);
                    respUnconfirmed.StatusCode.Should().Be(HttpStatusCode.OK);

                    var bodyConfirmed = await respConfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectPresentationWithDetailsResponseDto>>>();
                    var bodyUnconfirmed = await respUnconfirmed.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProjectPresentationWithDetailsResponseDto>>>();

                    bodyConfirmed!.Data!.Items.Should().ContainSingle(x => x.ProjectPresentation.Id == scenario.InscriptionAId);
                    bodyUnconfirmed!.Data!.Items.Should().BeEmpty();
                }
            }
        }

        [Fact]
        public async Task Committee_ByInscriptionAndPutTeachingAssignment_ShowsUnconfirmedAndRatifiesTeacher202()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            var assignPermissions = new[]
            {
                PermissionCodes.ProyectoGrado.N4PGPPA,
                PermissionCodes.ProyectoGrado.N4PGPAA
            };

            // ByInscription muestra tanto confirmado (201) como preseleccionado (202)
            using (var byInscReq = CreateRequest(
                HttpMethod.Get,
                $"/api/TeachingAssignment/ByInscription/{scenario.InscriptionAId}",
                1,
                assignPermissions))
            {
                var byInscResp = await client.SendAsync(byInscReq);
                byInscResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var byInscBody = await byInscResp.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
                byInscBody!.Data.Should().HaveCount(2);
                byInscBody.Data!.Should().ContainSingle(t => t.IdUser == Teacher201Id && t.IsConfirmed);
                byInscBody.Data!.Should().ContainSingle(t => t.IdUser == Teacher202Id && !t.IsConfirmed);
            }

            // PUT /api/TeachingAssignment/{id} ratifica a 202 (IsConfirmed pasa a true)
            using (var ratifyReq = CreateRequest(
                HttpMethod.Put,
                $"/api/TeachingAssignment/{scenario.Assignment202Id}",
                1,
                assignPermissions))
            {
                ratifyReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    Id = scenario.Assignment202Id,
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher202Id,
                    IdTypeTeachingAssignment = scenario.DirectorCargoId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                var ratifyResp = await client.SendAsync(ratifyReq);
                ratifyResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var ratifyBody = await ratifyResp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                ratifyBody!.Data.Should().NotBeNull();
                ratifyBody.Data!.Id.Should().Be(scenario.Assignment202Id);
                ratifyBody.Data.IsConfirmed.Should().BeTrue();
            }
        }

        [Fact]
        public async Task Student101_ByUserEndpoints_OnAllFourPhases_ReturnExactInscriptionAData()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            var studentPerms = new[]
            {
                PermissionCodes.ProyectoGrado.N3PGRP,
                PermissionCodes.ProyectoGrado.N3PGRA,
                PermissionCodes.ProyectoGrado.N3PGRPR,
                PermissionCodes.ProyectoGrado.N3PGCSU
            };

            using (var req = CreateRequest(HttpMethod.Get, $"/api/Proposal/ByUser/{Student101Id}", Student101Id, studentPerms))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<List<ProposalWithDetailsResponseDto>>>();
                body!.Data.Should().ContainSingle(p => p.Proposal.Id == scenario.InscriptionAId);
                body.Data!.Single().Students.Should().ContainSingle(s => s.IdUser == Student101Id);
            }

            using (var req = CreateRequest(HttpMethod.Get, $"/api/PreliminaryProject/ByUser/{Student101Id}", Student101Id, studentPerms))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<List<PreliminaryProjectWithDetailsResponseDto>>>();
                body!.Data.Should().ContainSingle(p => p.PreliminaryProject.Id == scenario.InscriptionAId);
                body.Data!.Single().Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
            }

            using (var req = CreateRequest(HttpMethod.Get, $"/api/ProjectFinal/ByUser/{Student101Id}", Student101Id, studentPerms))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<List<ProjectFinalWithDetailsResponseDto>>>();
                body!.Data.Should().ContainSingle(p => p.ProjectFinal.Id == scenario.InscriptionAId);
                body.Data!.Single().Proposal.Students.Should().ContainSingle(s => s.IdUser == Student101Id);
            }

            using (var req = CreateRequest(HttpMethod.Get, $"/api/ProjectPresentation/ByUser/{Student101Id}", Student101Id, studentPerms))
            {
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<List<ProjectPresentationWithDetailsResponseDto>>>();
                body!.Data.Should().ContainSingle(p => p.ProjectPresentation.Id == scenario.InscriptionAId);
                body.Data!.Single().Students.Should().ContainSingle(s => s.IdUser == Student101Id);
            }
        }

        [Fact]
        public async Task Student_ProposalSubsanacion_PutWhenNoPertinente_OwnerSucceedsAndPreservesObservation_NonMemberGetsForbidden()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory, StateStageCodes.PropNoPertinente);

            var payload = new ProposalDto
            {
                Id = scenario.InscriptionAId,
                Title = "Propuesta A Subsanada",
                Description = "Descripción corregida",
                Observation = "Intento de borrar observación",
                GeneralObjective = "Objetivo corregido",
                SpecificObjectives = new List<string> { "Obj 1 corregido" },
                IdResearchLine = scenario.ResearchLineId,
                IdResearchSubLine = scenario.ResearchSubLineId,
                IdStateStage = scenario.PropRadicadaStateId,
                StatusRegister = true
            };

            // Estudiante ajeno 102 obtiene 403 Forbidden
            using (var nonMemberReq = CreateRequest(
                HttpMethod.Put,
                $"/api/Proposal/{scenario.InscriptionAId}",
                Student102Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                nonMemberReq.Content = JsonContent.Create(payload);
                var nonMemberResp = await client.SendAsync(nonMemberReq);
                nonMemberResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Estudiante dueño 101 obtiene 200 OK, estado vuelve a PROP_RADICADA y conserva Observation del comité
            using (var ownerReq = CreateRequest(
                HttpMethod.Put,
                $"/api/Proposal/{scenario.InscriptionAId}",
                Student101Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                ownerReq.Content = JsonContent.Create(payload);
                var ownerResp = await client.SendAsync(ownerReq);
                ownerResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await ownerResp.Content.ReadFromJsonAsync<ApiResponse<ProposalDto>>();
                body!.Data.Should().NotBeNull();
                body.Data!.IdStateStage.Should().Be(scenario.PropRadicadaStateId);
                body.Data.Observation.Should().Be(scenario.ProposalAObservation);
                body.Data.Title.Should().Be("Propuesta A Subsanada");
            }
        }

        [Fact]
        public async Task Student_SuggestTeachingAssignment_OwnerDirectorUnconfirmed_JuradoBadRequest_NonMemberDenied()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            // 1. Estudiante dueño 101 sugiere DIRECTOR habilitado -> 201 Created con IsConfirmed == false
            using (var suggestDirectorReq = CreateRequest(
                HttpMethod.Post,
                "/api/TeachingAssignment",
                Student101Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                suggestDirectorReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher203Id,
                    IdTypeTeachingAssignment = scenario.DirectorCargoId,
                    IsConfirmed = true, // intenta falsificar confirmación; el backend fuerza false
                    StatusRegister = true
                });

                var resp = await client.SendAsync(suggestDirectorReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Created);

                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                body!.Data.Should().NotBeNull();
                body.Data!.IdTeacher.Should().Be(Teacher203Id);
                body.Data.IsConfirmed.Should().BeFalse();
            }

            // 2. Estudiante dueño 101 intenta sugerir JURADO_EVALUADOR -> 400 BadRequest
            using (var suggestJuradoReq = CreateRequest(
                HttpMethod.Post,
                "/api/TeachingAssignment",
                Student101Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                suggestJuradoReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher203Id,
                    IdTypeTeachingAssignment = scenario.JuradoCargoId,
                    IsConfirmed = false,
                    StatusRegister = true
                });

                var resp = await client.SendAsync(suggestJuradoReq);
                resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 3. Estudiante ajeno 102 intenta sugerir docente en Inscripción A -> denegado (401/403)
            using (var nonMemberReq = CreateRequest(
                HttpMethod.Post,
                "/api/TeachingAssignment",
                Student102Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                nonMemberReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher203Id,
                    IdTypeTeachingAssignment = scenario.DirectorCargoId,
                    IsConfirmed = false,
                    StatusRegister = true
                });

                var resp = await client.SendAsync(nonMemberReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }
        }

        [Fact]
        public async Task Proposal_Patch_RequiresCommitteePermission_N4PGPPR_AndRejectsStudent_N3PGRP()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int propPertinenteId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                propPertinenteId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PropPertinente).Id;
            }

            var patchDto = new ProposalPatchDto
            {
                IdStateStage = propPertinenteId,
                Observation = "Evaluación comité PG"
            };

            // 1. OwnerStudent (101, N3PGRP) -> 403 Forbidden
            using (var ownerReq = CreateRequest(HttpMethod.Patch, $"/api/Proposal/{scenario.InscriptionAId}", Student101Id, PermissionCodes.ProyectoGrado.N3PGRP))
            {
                ownerReq.Content = JsonContent.Create(patchDto);
                var resp = await client.SendAsync(ownerReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // 2. OtherStudent (102, N3PGRP) -> 403 Forbidden
            using (var otherReq = CreateRequest(HttpMethod.Patch, $"/api/Proposal/{scenario.InscriptionAId}", Student102Id, PermissionCodes.ProyectoGrado.N3PGRP))
            {
                otherReq.Content = JsonContent.Create(patchDto);
                var resp = await client.SendAsync(otherReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // 3. CommitteePg (305, N4PGPPR) -> 200 OK y persiste en BD
            using (var committeeReq = CreateRequest(HttpMethod.Patch, $"/api/Proposal/{scenario.InscriptionAId}", 305, PermissionCodes.ProyectoGrado.N4PGPPR))
            {
                committeeReq.Content = JsonContent.Create(patchDto);
                var resp = await client.SendAsync(committeeReq);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<ProposalDto>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().NotBeNull();
                body.Data!.IdStateStage.Should().Be(propPertinenteId);
                body.Data.Observation.Should().Be("Evaluación comité PG");
            }

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<Proposal>().FindAsync(scenario.InscriptionAId);
                persisted.Should().NotBeNull();
                persisted!.IdStateStage.Should().Be(propPertinenteId);
                persisted.Observation.Should().Be("Evaluación comité PG");
            }
        }

        [Fact]
        public async Task Proposal_Put_StudentSubsanationFromNoPertinente_TransitionsToRadicadaAndPreservesObservation()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory, StateStageCodes.PropNoPertinente);

            int propPertinenteId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                propPertinenteId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PropPertinente).Id;
            }

            // OwnerStudent intenta cambiar IdStateStage a PROP_PERTINENTE y borrar Observation -> backend fuerza PROP_RADICADA y preserva Observation
            var subsanationDto = new ProposalDto
            {
                Id = scenario.InscriptionAId,
                Title = "Propuesta A Subsanada Matriz",
                Description = "Descripción subsanada",
                Observation = "",
                GeneralObjective = "Objetivo subsanado",
                SpecificObjectives = new List<string> { "Obj subsanado" },
                IdResearchLine = scenario.ResearchLineId,
                IdResearchSubLine = scenario.ResearchSubLineId,
                IdStateStage = propPertinenteId,
                StatusRegister = true
            };

            using (var req = CreateRequest(HttpMethod.Put, $"/api/Proposal/{scenario.InscriptionAId}", Student101Id, PermissionCodes.ProyectoGrado.N3PGRP))
            {
                req.Content = JsonContent.Create(subsanationDto);
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<ProposalDto>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().NotBeNull();
                body.Data!.IdStateStage.Should().Be(scenario.PropRadicadaStateId);
                body.Data.Observation.Should().Be(scenario.ProposalAObservation);
            }

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<Proposal>().FindAsync(scenario.InscriptionAId);
                persisted.Should().NotBeNull();
                persisted!.IdStateStage.Should().Be(scenario.PropRadicadaStateId);
                persisted.Observation.Should().Be(scenario.ProposalAObservation);
            }
        }

        [Fact]
        public async Task TeachingAssignment_Put_ReassignToTeacherWithoutEnabledCargo_Returns400BadRequest()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int teacherWithoutCargoId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var idType = context.Set<IdentificationType>().First();
                var program = context.Set<AcademicProgram>().First();

                var teacherWithoutCargo = new User
                {
                    FirstName = "Docente",
                    LastName = "SinCargo",
                    Email = $"doc_sincargo_{Guid.NewGuid():N}@unicesar.edu.co",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                context.Set<User>().Add(teacherWithoutCargo);
                await context.SaveChangesAsync();
                teacherWithoutCargoId = teacherWithoutCargo.Id;
            }

            var reassignDto = new TeachingAssignmentDto
            {
                Id = scenario.Assignment202Id,
                IdInscriptionModality = scenario.InscriptionAId,
                IdTeacher = teacherWithoutCargoId,
                IdTypeTeachingAssignment = scenario.DirectorCargoId,
                IsConfirmed = true,
                StatusRegister = true
            };

            using var req = CreateRequest(
                HttpMethod.Put,
                $"/api/TeachingAssignment/{scenario.Assignment202Id}",
                305,
                PermissionCodes.ProyectoGrado.N4PGPPA);
            req.Content = JsonContent.Create(reassignDto);

            var resp = await client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var body = await resp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            body.Should().NotBeNull();
            body!.Success.Should().BeFalse();

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<TeachingAssignment>().FindAsync(scenario.Assignment202Id);
                persisted.Should().NotBeNull();
                persisted!.IdTeacher.Should().Be(Teacher202Id);
            }
        }

        [Fact]
        public async Task PreliminaryProject_TwoConfirmedEvaluatorsRequiredForEnEvaluacion_Matrix()
        {
            var storageMock = new Mock<IFileStorageService>();
            storageMock
                .Setup(s => s.SaveFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("anteproyecto_subsanado.pdf");

            using var baseFactory = new CustomWebApplicationFactory();
            using var factory = baseFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IFileStorageService));
                    if (descriptor != null)
                        services.Remove(descriptor);

                    services.AddSingleton(_ => storageMock.Object);
                });
            });
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int anteproyectoDocTypeId;
            int apRadicadoPendAsigEvalId;
            int apEnEvaluacionId;

            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var apStage = context.Set<StageModality>().First(s => s.Code == StageModalityCodes.PgFaseAnteproyecto);

                var apConObservaciones = context.Set<StateStage>().FirstOrDefault(s => s.Code == StateStageCodes.ApConObservaciones);
                if (apConObservaciones == null)
                {
                    apConObservaciones = new StateStage
                    {
                        Code = StateStageCodes.ApConObservaciones,
                        Name = "Anteproyecto con Observaciones",
                        IdStageModality = apStage.Id,
                        StatusRegister = true,
                        OperationRegister = "Seed"
                    };
                    context.Set<StateStage>().Add(apConObservaciones);
                    await context.SaveChangesAsync();
                }

                apRadicadoPendAsigEvalId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApRadicadoPendAsigEval).Id;
                apEnEvaluacionId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApEnEvaluacion).Id;
                anteproyectoDocTypeId = context.Set<DocumentType>().First(dt => dt.Code == DocumentTypeCodes.AnteproyectoEntregable).Id;

                var preliminary = await context.Set<PreliminaryProject>().FindAsync(scenario.InscriptionAId);
                preliminary!.IdStateStage = apConObservaciones.Id;

                // Exactamente 1 JURADO_EVALUADOR confirmado previo
                context.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher201Id,
                    IdTypeTeachingAssignment = scenario.JuradoCargoId,
                    IsConfirmed = true,
                    RevocationDate = null,
                    StatusRegister = true
                });

                await context.SaveChangesAsync();
            }

            // 1. OwnerStudent sube entregable de Anteproyecto desde AP_CON_OBSERVACIONES con solo 1 jurado -> AP_RADICADO_PEND_ASIG_EVAL
            var uploadContent = new MultipartFormDataContent();
            uploadContent.Add(new StringContent(scenario.InscriptionAId.ToString()), "IdInscriptionModality");
            uploadContent.Add(new StringContent(anteproyectoDocTypeId.ToString()), "IdDocumentType");
            uploadContent.Add(new StringContent("Anteproyecto Subsanado v2"), "Name");
            uploadContent.Add(new StringContent(Student101Id.ToString()), "IdUserCreatedAt");
            uploadContent.Add(new StringContent("Subsanacion"), "OperationRegister");
            var pdfContent = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
            pdfContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
            uploadContent.Add(pdfContent, "File", "anteproyecto_v2.pdf");

            using (var uploadReq = CreateRequest(HttpMethod.Post, "/api/Document", Student101Id, PermissionCodes.ProyectoGrado.N3PGRA))
            {
                uploadReq.Content = uploadContent;
                var uploadResp = await client.SendAsync(uploadReq);
                uploadResp.StatusCode.Should().Be(HttpStatusCode.Created);

                var uploadBody = await uploadResp.Content.ReadFromJsonAsync<ApiResponse<DocumentDto>>();
                uploadBody.Should().NotBeNull();
                uploadBody!.Success.Should().BeTrue();
            }

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var preliminary = await verifyContext.Set<PreliminaryProject>().FindAsync(scenario.InscriptionAId);
                preliminary.Should().NotBeNull();
                preliminary!.IdStateStage.Should().Be(apRadicadoPendAsigEvalId);
            }

            // 2. CommitteePg asigna 2do JURADO_EVALUADOR distinto confirmado -> 201 Created y avanza a AP_EN_EVALUACION
            using (var assignReq = CreateRequest(HttpMethod.Post, "/api/TeachingAssignment", 305, PermissionCodes.ProyectoGrado.N4PGPAA))
            {
                assignReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = scenario.InscriptionAId,
                    IdTeacher = Teacher202Id,
                    IdTypeTeachingAssignment = scenario.JuradoCargoId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                var assignResp = await client.SendAsync(assignReq);
                assignResp.StatusCode.Should().Be(HttpStatusCode.Created);

                var assignBody = await assignResp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                assignBody.Should().NotBeNull();
                assignBody!.Success.Should().BeTrue();
                assignBody.Data!.IsConfirmed.Should().BeTrue();
            }

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var preliminary = await verifyContext.Set<PreliminaryProject>().FindAsync(scenario.InscriptionAId);
                preliminary.Should().NotBeNull();
                preliminary!.IdStateStage.Should().Be(apEnEvaluacionId);
            }
        }

        [Fact]
        public async Task TeachingAssignment_GetByInscription_EnforcesOwnershipConfirmedTeacherOrCommitteePermission()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            var endpoint = $"/api/TeachingAssignment/ByInscription/{scenario.InscriptionAId}";

            // Estudiante dueño (101) puede consultar sus asignaciones
            using (var ownerReq = CreateRequest(
                HttpMethod.Get,
                endpoint,
                Student101Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                var ownerResp = await client.SendAsync(ownerReq);
                ownerResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await ownerResp.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().HaveCount(2);
                body.Data!.Should().ContainSingle(t => t.IdUser == Teacher201Id && t.IsConfirmed);
                body.Data!.Should().ContainSingle(t => t.IdUser == Teacher202Id && !t.IsConfirmed);
            }

            // Estudiante ajeno (102) recibe 403 Forbidden
            using (var otherStudentReq = CreateRequest(
                HttpMethod.Get,
                endpoint,
                Student102Id,
                PermissionCodes.ProyectoGrado.N3PGRP))
            {
                var otherStudentResp = await client.SendAsync(otherStudentReq);
                otherStudentResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente propuesto no confirmado (202, IsConfirmed = false) recibe 403 Forbidden
            using (var unconfirmedTeacherReq = CreateRequest(
                HttpMethod.Get,
                endpoint,
                Teacher202Id,
                PermissionCodes.ProyectoGrado.N4PGPPC,
                PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                var unconfirmedTeacherResp = await client.SendAsync(unconfirmedTeacherReq);
                unconfirmedTeacherResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente director confirmado (201, IsConfirmed = true) puede consultar -> 200 OK
            using (var confirmedDirectorReq = CreateRequest(
                HttpMethod.Get,
                endpoint,
                Teacher201Id,
                PermissionCodes.ProyectoGrado.N4PGPPC))
            {
                var confirmedDirectorResp = await client.SendAsync(confirmedDirectorReq);
                confirmedDirectorResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await confirmedDirectorResp.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().HaveCount(2);
            }

            // Docente de otro proyecto (203) con solo permiso de revisión recibe 403 Forbidden
            using (var unassignedTeacherReq = CreateRequest(
                HttpMethod.Get,
                endpoint,
                Teacher203Id,
                PermissionCodes.ProyectoGrado.N4PGPPC))
            {
                var unassignedTeacherResp = await client.SendAsync(unassignedTeacherReq);
                unassignedTeacherResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Comité PG con permiso de gestión/asignación (N4PGPPA / N4PGPPG) recibe 200 OK
            foreach (var committeePerm in new[] { PermissionCodes.ProyectoGrado.N4PGPPA, PermissionCodes.ProyectoGrado.N4PGPPG })
            {
                using var committeeReq = CreateRequest(HttpMethod.Get, endpoint, 305, committeePerm);
                var committeeResp = await client.SendAsync(committeeReq);
                committeeResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await committeeResp.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().HaveCount(2);
            }

            // Inscripción inexistente: actor sin permiso global/de gestión recibe 403; comité recibe 200 con lista vacía
            const string nonExistentEndpoint = "/api/TeachingAssignment/ByInscription/999999";

            using (var nonExistentTeacherReq = CreateRequest(
                HttpMethod.Get,
                nonExistentEndpoint,
                Teacher203Id,
                PermissionCodes.ProyectoGrado.N4PGPPC))
            {
                var resp = await client.SendAsync(nonExistentTeacherReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            using (var nonExistentCommitteeReq = CreateRequest(
                HttpMethod.Get,
                nonExistentEndpoint,
                305,
                PermissionCodes.ProyectoGrado.N4PGPPA))
            {
                var resp = await client.SendAsync(nonExistentCommitteeReq);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
                body.Should().NotBeNull();
                body!.Data.Should().BeEmpty();
            }
        }

        [Fact]
        public async Task CreateProposal_EnforcesInscriptionOwnership_AntiIdor()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int freshInscriptionId;
            int propInitialStateId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var templateInsc = await context.Set<InscriptionModality>().FindAsync(scenario.InscriptionAId);
                var pgPropuestaStageId = context.Set<StageModality>()
                    .First(s => s.IdModality == templateInsc!.IdModality && s.Code == StageModalityCodes.PgFasePropuesta).Id;
                propInitialStateId = context.Set<StateStage>()
                    .First(s => s.IdStageModality == pgPropuestaStageId && s.IsInitialState && s.StatusRegister).Id;

                var freshInsc = new InscriptionModality
                {
                    IdModality = templateInsc!.IdModality,
                    IdStageModality = pgPropuestaStageId,
                    IdStateInscription = templateInsc.IdStateInscription,
                    IdAcademicPeriod = templateInsc.IdAcademicPeriod,
                    Observations = "Nueva inscripción para radicar propuesta",
                    StatusRegister = true,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                context.Set<InscriptionModality>().Add(freshInsc);
                await context.SaveChangesAsync();

                context.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = freshInsc.Id,
                    IdUser = Student101Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
                freshInscriptionId = freshInsc.Id;
            }

            var dto = new CreateProposalDto
            {
                Id = freshInscriptionId,
                Title = "Propuesta Actor Matrix Validada",
                Description = "Descripción técnica de prueba",
                GeneralObjective = "Objetivo general validado",
                SpecificObjectives = new List<string> { "Objetivo específico 1" },
                IdResearchLine = scenario.ResearchLineId,
                IdResearchSubLine = scenario.ResearchSubLineId,
                Observation = "Radicación inicial"
            };

            // 1. Estudiante no miembro intenta crear propuesta sobre inscripción ajena -> 403 Forbidden
            using (var alienReq = CreateRequest(HttpMethod.Post, "/api/Proposal", Student102Id, PermissionCodes.ProyectoGrado.N3PGRP))
            {
                alienReq.Content = JsonContent.Create(dto);
                var alienRes = await client.SendAsync(alienReq);
                alienRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // 2. Estudiante propietario crea propuesta -> 200 OK, persistida en estado inicial y notificación encolada
            factory.EnqueuedJobs.Clear();
            using (var ownerReq = CreateRequest(HttpMethod.Post, "/api/Proposal", Student101Id, PermissionCodes.ProyectoGrado.N3PGRP))
            {
                ownerReq.Content = JsonContent.Create(dto);
                var ownerRes = await client.SendAsync(ownerReq);
                ownerRes.StatusCode.Should().Be(HttpStatusCode.OK);

                var body = await ownerRes.Content.ReadFromJsonAsync<ApiResponse<ProposalDto>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data!.Id.Should().Be(freshInscriptionId);
                body.Data.IdStateStage.Should().Be(propInitialStateId);
            }

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<Proposal>().FindAsync(freshInscriptionId);
                persisted.Should().NotBeNull();
                persisted!.IdStateStage.Should().Be(propInitialStateId);
            }

            factory.EnqueuedJobs.Should().Contain(j => j.MethodName == "HandleProposalCreationAsync");
        }

        [Fact]
        public async Task Patch_PreliminaryProject_ProjectFinal_And_Presentation_EnforceActorOwnershipAndConfirmedAssignment()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int apAprobadoId;
            int pfObsId;
            int pfAprobadoId;
            int sustReintentoId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var states = context.Set<StateStage>().ToList();
                apAprobadoId = states.First(s => s.Code == StateStageCodes.ApAprobado).Id;
                pfObsId = states.First(s => s.Code == StateStageCodes.PfinfInformeConObservaciones).Id;
                pfAprobadoId = states.First(s => s.Code == StateStageCodes.PfinfInformeAprobado).Id;
                sustReintentoId = states.First(s => s.Code == StateStageCodes.SustNoAprobadaReintento).Id;
            }

            // ── Anteproyecto (PATCH /api/PreliminaryProject/{id}) ─────────────────────────
            // Estudiante no miembro -> 403
            using (var alienApReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Student102Id, PermissionCodes.ProyectoGrado.N3PGRA))
            {
                alienApReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto { Observations = "Intruso" });
                var res = await client.SendAsync(alienApReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Estudiante dueño intenta auto-aprobar -> 403
            using (var selfApReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Student101Id, PermissionCodes.ProyectoGrado.N3PGRA))
            {
                selfApReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto { IdStateStage = apAprobadoId });
                var res = await client.SendAsync(selfApReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente NO confirmado -> 403
            using (var unconfirmedApReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                unconfirmedApReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto { IdStateStage = apAprobadoId });
                var res = await client.SendAsync(unconfirmedApReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente confirmado en otra inscripción -> 403
            using (var crossApReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Teacher203Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                crossApReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto { IdStateStage = apAprobadoId });
                var res = await client.SendAsync(crossApReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Salto directo desde AP_RADICADO_PEND_ASIG_EVAL a AP_APROBADO en InscriptionB (por docente confirmado 203,
            // cargo DIRECTOR) -> 403 Forbidden: el hardening exige cargo JURADO_EVALUADOR para mutar IdStateStage
            // sin permiso de gestión del comité.
            using (var invalidJumpReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionBId}", Teacher203Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                invalidJumpReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto { IdStateStage = apAprobadoId });
                var res = await client.SendAsync(invalidJumpReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente confirmado 201 con cargo DIRECTOR (sin permiso de gestión): el hardening exige
            // JURADO_EVALUADOR para mutar IdStateStage -> 403 Forbidden antes de la validación de jurados.
            using (var insufficientJurorsReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                insufficientJurorsReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto
                {
                    IdStateStage = apAprobadoId,
                    Observations = "Intento con menos de 2 jurados"
                });
                var insufficientRes = await client.SendAsync(insufficientJurorsReq);
                insufficientRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            using (var addJurorsScope = factory.Services.CreateScope())
            {
                var addJurorsContext = addJurorsScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var idTypeId = addJurorsContext.Set<IdentificationType>().First(x => x.StatusRegister).Id;
                var programId = addJurorsContext.Set<AcademicProgram>().First(x => x.StatusRegister).Id;
                if (addJurorsContext.Set<User>().Find(204) == null)
                {
                    addJurorsContext.Set<User>().Add(new User
                    {
                        Id = 204,
                        FirstName = "Jurado",
                        LastName = "DoscientosCuatro",
                        Email = "jurado204@test.edu",
                        Identification = "204204204",
                        IdIdentificationType = idTypeId,
                        IdAcademicProgram = programId,
                        StatusRegister = true
                    });
                }

                addJurorsContext.Set<TeachingAssignment>().AddRange(
                    new TeachingAssignment
                    {
                        IdInscriptionModality = scenario.InscriptionAId,
                        IdTeacher = Teacher201Id,
                        IdTypeTeachingAssignment = scenario.JuradoCargoId,
                        IsConfirmed = true,
                        StatusRegister = true,
                        CreatedAt = DateTimeOffset.UtcNow
                    },
                    new TeachingAssignment
                    {
                        IdInscriptionModality = scenario.InscriptionAId,
                        IdTeacher = 204,
                        IdTypeTeachingAssignment = scenario.JuradoCargoId,
                        IsConfirmed = true,
                        StatusRegister = true,
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                await addJurorsContext.SaveChangesAsync();
            }

            // Docente confirmado 201 en InscriptionA con 2 jurados confirmados (AP_EN_EVALUACION -> AP_APROBADO) -> 200 OK + BD + job
            factory.EnqueuedJobs.Clear();
            using (var okApReq = CreateRequest(HttpMethod.Patch, $"/api/PreliminaryProject/{scenario.InscriptionAId}", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPAR))
            {
                okApReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto
                {
                    IdStateStage = apAprobadoId,
                    Observations = "Anteproyecto aprobado por docente confirmado"
                });
                var res = await client.SendAsync(okApReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var verifyApScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyApScope.ServiceProvider.GetRequiredService<AppDbContext>();
                verifyContext.Set<PreliminaryProject>().Find(scenario.InscriptionAId)!.IdStateStage.Should().Be(apAprobadoId);
            }
            factory.EnqueuedJobs.Should().Contain(j => j.MethodName == "HandlePreliminaryProjectChangeAsync");

            // ── Proyecto Final (PATCH /api/ProjectFinal/{id}) ─────────────────────────────
            // Estudiante no miembro -> 403
            using (var alienPfReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectFinal/{scenario.InscriptionAId}", Student102Id, PermissionCodes.ProyectoGrado.N3PGRPR))
            {
                alienPfReq.Content = JsonContent.Create(new ProjectFinalPatchDto { Observations = "Intruso PF" });
                var res = await client.SendAsync(alienPfReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Estudiante dueño intenta auto-aprobar -> 403
            using (var selfPfReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectFinal/{scenario.InscriptionAId}", Student101Id, PermissionCodes.ProyectoGrado.N3PGRPR))
            {
                selfPfReq.Content = JsonContent.Create(new ProjectFinalPatchDto { IdStateStage = pfAprobadoId });
                var res = await client.SendAsync(selfPfReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente no confirmado -> 403
            using (var unconfirmedPfReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectFinal/{scenario.InscriptionAId}", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPPRR))
            {
                unconfirmedPfReq.Content = JsonContent.Create(new ProjectFinalPatchDto { IdStateStage = pfObsId });
                var res = await client.SendAsync(unconfirmedPfReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente confirmado 201 emite observaciones -> 200 OK + BD + job
            factory.EnqueuedJobs.Clear();
            using (var okPfReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectFinal/{scenario.InscriptionAId}", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPPRR))
            {
                okPfReq.Content = JsonContent.Create(new ProjectFinalPatchDto
                {
                    IdStateStage = pfObsId,
                    Observations = "Ajustar conclusiones"
                });
                var res = await client.SendAsync(okPfReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var verifyPfScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyPfScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var pf = verifyContext.Set<ProjectFinal>().Find(scenario.InscriptionAId);
                pf!.IdStateStage.Should().Be(pfObsId);
                pf.Observations.Should().Be("Ajustar conclusiones");
            }
            factory.EnqueuedJobs.Should().Contain(j => j.MethodName == "HandleProjectFinalChangeAsync");

            // ── Sustentación (PATCH /api/ProjectPresentation/{id}) ────────────────────────
            // Docente no confirmado -> 403
            using (var unconfirmedPresReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionAId}", Teacher202Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                unconfirmedPresReq.Content = JsonContent.Create(new Application.Shared.DTOs.ProjectPresentations.ProjectPresentationPatchDto { Observations = "No confirmado" });
                var res = await client.SendAsync(unconfirmedPresReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente confirmado solo en otra inscripción -> 403
            using (var crossPresReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionAId}", Teacher203Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                crossPresReq.Content = JsonContent.Create(new Application.Shared.DTOs.ProjectPresentations.ProjectPresentationPatchDto { Observations = "Cruzado" });
                var res = await client.SendAsync(crossPresReq);
                res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // Docente confirmado 201 evalúa sustentación -> 200 OK + BD + job
            factory.EnqueuedJobs.Clear();
            using (var okPresReq = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionAId}", Teacher201Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                okPresReq.Content = JsonContent.Create(new Application.Shared.DTOs.ProjectPresentations.ProjectPresentationPatchDto
                {
                    IdStateStage = sustReintentoId,
                    Observations = "Jurado confirma programación y evalúa intento 1"
                });
                var res = await client.SendAsync(okPresReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var verifyPresScope = factory.Services.CreateScope())
            {
                var verifyContext = verifyPresScope.ServiceProvider.GetRequiredService<AppDbContext>();
                verifyContext.Set<ProjectPresentation>().Find(scenario.InscriptionAId)!.IdStateStage.Should().Be(sustReintentoId);
            }
            factory.EnqueuedJobs.Should().Contain(j => j.MethodName == "HandleProjectPresentationChangeAsync");
        }

        [Fact]
        public async Task Proposal_Put_ByCommittee_And_PresentationScheduleVsVerdict_And_CrossStageTransitions_AreEnforced()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory, StateStageCodes.PropNoPertinente);

            int propPertinenteId;
            int sustProgramadaId;
            int sustAprobadaId;
            int apEnEvalId;
            int paInscripcionAprobadaId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                propPertinenteId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PropPertinente).Id;
                sustProgramadaId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.SustProgramada).Id;
                sustAprobadaId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.SustAprobada).Id;
                apEnEvalId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApEnEvaluacion).Id;
                paInscripcionAprobadaId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PaInscripcionAprobada).Id;
            }

            // 1. PUT /api/Proposal/{id}: evaluador con solo N4PGPPR recibe 403 Forbidden; gestor N4PGPPG preserva IdStateStage existente,
            //    respeta MaxSpecificObjectives y rechaza propuestas ya cerradas con 400 BadRequest.
            var committeePutDto = new ProposalDto
            {
                Id = scenario.InscriptionAId,
                Title = "Titulo editado por comite",
                Description = "Desc",
                Observation = "Obs",
                GeneralObjective = "Obj",
                SpecificObjectives = new List<string> { "Obj 1" },
                IdResearchLine = scenario.ResearchLineId,
                IdResearchSubLine = scenario.ResearchSubLineId,
                IdStateStage = propPertinenteId,
                StatusRegister = true
            };
            using (var evaluatorPutReq = CreateRequest(HttpMethod.Put, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPR))
            {
                evaluatorPutReq.Content = JsonContent.Create(committeePutDto);
                (await client.SendAsync(evaluatorPutReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }
            using (var committeePutReq = CreateRequest(HttpMethod.Put, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPG))
            {
                committeePutReq.Content = JsonContent.Create(committeePutDto);
                var res = await client.SendAsync(committeePutReq);
                res.StatusCode.Should().Be(HttpStatusCode.OK);
                var payload = await res.Content.ReadFromJsonAsync<ApiResponse<ProposalDto>>();
                payload!.Data!.IdStateStage.Should().NotBe(propPertinenteId);
            }

            // 1b. PUT /api/Proposal/{id} excediendo MaxSpecificObjectives -> 400 BadRequest
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var pgModality = context.Set<Modality>().First(m => m.Code == ModalityCodes.ProyectoGrado);
                pgModality.MaxSpecificObjectives = 3;
                await context.SaveChangesAsync();
            }
            using (var tooManyObjectivesReq = CreateRequest(HttpMethod.Put, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPG))
            {
                tooManyObjectivesReq.Content = JsonContent.Create(committeePutDto with
                {
                    SpecificObjectives = new List<string> { "O1", "O2", "O3", "O4" }
                });
                (await client.SendAsync(tooManyObjectivesReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 1c. PUT /api/Proposal/{id} por N4PGPPG cuando la propuesta ya está cerrada (PROP_PERTINENTE) -> 400 BadRequest
            int originalProposalAStateId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var prop = await context.Set<Proposal>().FindAsync(scenario.InscriptionAId);
                originalProposalAStateId = prop!.IdStateStage;
                prop.IdStateStage = propPertinenteId;
                await context.SaveChangesAsync();
            }
            using (var closedPutReq = CreateRequest(HttpMethod.Put, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPG))
            {
                closedPutReq.Content = JsonContent.Create(committeePutDto);
                (await client.SendAsync(closedPutReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var prop = await context.Set<Proposal>().FindAsync(scenario.InscriptionAId);
                prop!.IdStateStage = originalProposalAStateId;
                await context.SaveChangesAsync();
            }

            // 2. ProjectPresentation: InscriptionB esta en SUST_PENDIENTE_PROGRAMACION
            // 2a. Jurado (N4PGPSR) no puede emitir dictamen si aun no esta SUST_PROGRAMADA -> 400 BadRequest
            using (var prematureVerdict = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionBId}", Teacher203Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                prematureVerdict.Content = JsonContent.Create(new ProjectPresentationPatchDto
                {
                    IdStateStage = sustAprobadaId,
                    Observations = "Intento sin programar"
                });
                (await client.SendAsync(prematureVerdict)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 2b. Jurado puro (N4PGPSR sin N4PGPSG) no puede programar sesion ni tocar campos logisticos -> 403 Forbidden
            using (var jurorScheduleAttempt = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionBId}", Teacher203Id, PermissionCodes.ProyectoGrado.N4PGPSR))
            {
                jurorScheduleAttempt.Content = JsonContent.Create(new ProjectPresentationPatchDto
                {
                    IdStateStage = sustProgramadaId,
                    ScheduledDateTime = DateTimeOffset.UtcNow.AddDays(3),
                    PresentationModality = "VIRTUAL",
                    LocationOrLink = "https://meet.example/room"
                });
                (await client.SendAsync(jurorScheduleAttempt)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // 2c. Gestor (N4PGPSG sin N4PGPSR) programa SUST_PROGRAMADA -> 200 OK, pero NO puede emitir veredicto -> 403 Forbidden
            using (var managerSchedule = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionBId}", 502, PermissionCodes.ProyectoGrado.N4PGPSG))
            {
                managerSchedule.Content = JsonContent.Create(new ProjectPresentationPatchDto
                {
                    IdStateStage = sustProgramadaId,
                    ScheduledDateTime = DateTimeOffset.UtcNow.AddDays(4),
                    PresentationModality = "VIRTUAL",
                    LocationOrLink = "https://meet.example/sust-b"
                });
                (await client.SendAsync(managerSchedule)).StatusCode.Should().Be(HttpStatusCode.OK);
            }
            using (var managerVerdictAttempt = CreateRequest(HttpMethod.Patch, $"/api/ProjectPresentation/{scenario.InscriptionBId}", 502, PermissionCodes.ProyectoGrado.N4PGPSG))
            {
                managerVerdictAttempt.Content = JsonContent.Create(new ProjectPresentationPatchDto
                {
                    IdStateStage = sustAprobadaId,
                    Observations = "Gestor intentando calificar"
                });
                (await client.SendAsync(managerVerdictAttempt)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            // 3. Transicion cross-stage (Propuesta -> AP_EN_EVALUACION) y cross-modality (PA estado en PG) -> 400 BadRequest
            using (var crossStageReq = CreateRequest(HttpMethod.Patch, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPR))
            {
                crossStageReq.Content = JsonContent.Create(new { IdStateStage = apEnEvalId });
                (await client.SendAsync(crossStageReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
            using (var crossModalityReq = CreateRequest(HttpMethod.Patch, $"/api/Proposal/{scenario.InscriptionAId}", 501, PermissionCodes.ProyectoGrado.N4PGPPR))
            {
                crossModalityReq.Content = JsonContent.Create(new { IdStateStage = paInscripcionAprobadaId });
                (await client.SendAsync(crossModalityReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 4. Desactivar UserInscriptionModality excluye inscripcion en todos los ByUser de PG
            using (var deactivateScope = factory.Services.CreateScope())
            {
                var ctx = deactivateScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var uim = ctx.Set<UserInscriptionModality>().First(x => x.IdInscriptionModality == scenario.InscriptionAId && x.IdUser == Student101Id);
                uim.StatusRegister = false;
                await ctx.SaveChangesAsync();
            }

            foreach (var byUserUrl in new[]
            {
                $"/api/Proposal/ByUser/{Student101Id}",
                $"/api/PreliminaryProject/ByUser/{Student101Id}",
                $"/api/ProjectFinal/ByUser/{Student101Id}",
                $"/api/ProjectPresentation/ByUser/{Student101Id}"
            })
            {
                using var req = CreateRequest(HttpMethod.Get, byUserUrl, Student101Id,
                    PermissionCodes.ProyectoGrado.N3PGRP,
                    PermissionCodes.ProyectoGrado.N3PGRA,
                    PermissionCodes.ProyectoGrado.N3PGRPR,
                    PermissionCodes.ProyectoGrado.N3PGCSU);
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
                var json = await resp.Content.ReadAsStringAsync();
                json.Should().NotContain($"\"id\":{scenario.InscriptionAId}");
            }
        }

        [Fact]
        public async Task TeachingAssignment_PutDuplicateAndPatchStatus_EnforceUniquenessAndAdvanceAnteproyecto()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            int juror1AssignId;
            int apEnEvaluacionId;
            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                apEnEvaluacionId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApEnEvaluacion).Id;
                var apPendAsigId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.ApRadicadoPendAsigEval).Id;

                var preliminary = await context.Set<PreliminaryProject>().FindAsync(scenario.InscriptionBId);
                preliminary!.IdStateStage = apPendAsigId;

                var juror1 = new TeachingAssignment
                {
                    IdInscriptionModality = scenario.InscriptionBId,
                    IdTeacher = Teacher201Id,
                    IdTypeTeachingAssignment = scenario.JuradoCargoId,
                    IsConfirmed = true,
                    StatusRegister = true,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                context.Set<TeachingAssignment>().Add(juror1);
                await context.SaveChangesAsync();
                juror1AssignId = juror1.Id;
            }

            // PUT duplicando el mismo cargo activo sobre Teacher203/Director -> 400 BadRequest
            using (var putDupReq = CreateRequest(HttpMethod.Put, $"/api/TeachingAssignment/{juror1AssignId}", 501, PermissionCodes.ProyectoGrado.N4PGPAA))
            {
                putDupReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    Id = juror1AssignId,
                    IdInscriptionModality = scenario.InscriptionBId,
                    IdTeacher = Teacher203Id,
                    IdTypeTeachingAssignment = scenario.DirectorCargoId,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                (await client.SendAsync(putDupReq)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // Crear jurado 2 confirmado, luego revocar via PATCH /status -> RevocationDate != null & IsConfirmed == false;
            // Reactivar via PATCH /status -> RevocationDate == null & IsConfirmed == true & avanza Anteproyecto a AP_EN_EVALUACION
            int juror2AssignId;
            using (var createJuror2 = CreateRequest(HttpMethod.Post, "/api/TeachingAssignment", 501, PermissionCodes.ProyectoGrado.N4PGPAA))
            {
                createJuror2.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = scenario.InscriptionBId,
                    IdTeacher = Teacher202Id,
                    IdTypeTeachingAssignment = scenario.JuradoCargoId,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                var res = await client.SendAsync(createJuror2);
                res.StatusCode.Should().Be(HttpStatusCode.Created);
                juror2AssignId = (await res.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>())!.Data!.Id;
            }

            // Revocar via PATCH /status
            using (var revokeReq = CreateRequest(HttpMethod.Patch, $"/api/TeachingAssignment/{juror2AssignId}/status", 501, PermissionCodes.ProyectoGrado.N4PGPAA))
            {
                revokeReq.Content = JsonContent.Create(new UpdateStatusRequestDto { StatusRegister = false, IdUserUpdateAt = 501, OperationRegister = "RevokeMatrix" });
                (await client.SendAsync(revokeReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }
            using (var checkScope = factory.Services.CreateScope())
            {
                var ctx = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var revoked = await ctx.Set<TeachingAssignment>().FindAsync(juror2AssignId);
                revoked!.StatusRegister.Should().BeFalse();
                revoked.RevocationDate.Should().NotBeNull();
                revoked.IsConfirmed.Should().BeFalse();

                // Regresar anteproyecto a AP_RADICADO_PEND_ASIG_EVAL para probar avance al reactivar jurado 2
                var prelim = await ctx.Set<PreliminaryProject>().FindAsync(scenario.InscriptionBId);
                prelim!.IdStateStage = ctx.Set<StateStage>().First(s => s.Code == StateStageCodes.ApRadicadoPendAsigEval).Id;
                await ctx.SaveChangesAsync();
            }

            factory.EnqueuedJobs.Clear();
            using (var reactivateReq = CreateRequest(HttpMethod.Patch, $"/api/TeachingAssignment/{juror2AssignId}/status", 501, PermissionCodes.ProyectoGrado.N4PGPAA))
            {
                reactivateReq.Content = JsonContent.Create(new UpdateStatusRequestDto { StatusRegister = true, IdUserUpdateAt = 501, OperationRegister = "ReactivateMatrix" });
                (await client.SendAsync(reactivateReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }
            using (var verifyScope = factory.Services.CreateScope())
            {
                var ctx = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var active = await ctx.Set<TeachingAssignment>().FindAsync(juror2AssignId);
                active!.StatusRegister.Should().BeTrue();
                active.RevocationDate.Should().BeNull();
                active.IsConfirmed.Should().BeTrue();

                var prelim = await ctx.Set<PreliminaryProject>().FindAsync(scenario.InscriptionBId);
                prelim!.IdStateStage.Should().Be(apEnEvaluacionId);
            }
            factory.EnqueuedJobs.Should().Contain(j => j.MethodName == "HandlePreliminaryProjectChangeAsync");
        }

        [Fact]
        public async Task RevokedOrInactiveTeacherAssignment_BlockedWithForbidden_OnPreliminaryProjectFinalAndPresentation()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            var scenario = await SeedScenarioAsync(factory);

            const int revokedTeacherId = 205;
            const int inactiveTeacherId = 206;
            int apConObsId;
            int pfObsId;
            int sustReintentoId;

            using (var scope = factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var idTypeId = context.Set<IdentificationType>().First(x => x.StatusRegister).Id;
                var programId = context.Set<AcademicProgram>().First(x => x.StatusRegister).Id;

                context.Set<User>().AddRange(
                    new User
                    {
                        Id = revokedTeacherId,
                        FirstName = "Docente",
                        LastName = "Revocado",
                        Email = "doc205@unicesar.edu.co",
                        Identification = "205205205",
                        IdIdentificationType = idTypeId,
                        IdAcademicProgram = programId,
                        StatusRegister = true
                    },
                    new User
                    {
                        Id = inactiveTeacherId,
                        FirstName = "Docente",
                        LastName = "Inactivo",
                        Email = "doc206@unicesar.edu.co",
                        Identification = "206206206",
                        IdIdentificationType = idTypeId,
                        IdAcademicProgram = programId,
                        StatusRegister = true
                    });

                context.Set<TeachingAssignment>().AddRange(
                    new TeachingAssignment
                    {
                        IdInscriptionModality = scenario.InscriptionAId,
                        IdTeacher = revokedTeacherId,
                        IdTypeTeachingAssignment = scenario.JuradoCargoId,
                        IsConfirmed = true,
                        RevocationDate = DateTimeOffset.UtcNow.AddDays(-1),
                        StatusRegister = true,
                        CreatedAt = DateTimeOffset.UtcNow
                    },
                    new TeachingAssignment
                    {
                        IdInscriptionModality = scenario.InscriptionAId,
                        IdTeacher = inactiveTeacherId,
                        IdTypeTeachingAssignment = scenario.JuradoCargoId,
                        IsConfirmed = true,
                        RevocationDate = null,
                        StatusRegister = false,
                        CreatedAt = DateTimeOffset.UtcNow
                    });

                var apStage = context.Set<StageModality>().First(s => s.Code == StageModalityCodes.PgFaseAnteproyecto);
                var apConObs = context.Set<StateStage>().FirstOrDefault(s => s.Code == StateStageCodes.ApConObservaciones);
                if (apConObs == null)
                {
                    apConObs = new StateStage
                    {
                        Code = StateStageCodes.ApConObservaciones,
                        Name = "Anteproyecto con Observaciones",
                        IdStageModality = apStage.Id,
                        StatusRegister = true
                    };
                    context.Set<StateStage>().Add(apConObs);
                }

                await context.SaveChangesAsync();

                apConObsId = apConObs.Id;
                pfObsId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.PfinfInformeConObservaciones).Id;
                sustReintentoId = context.Set<StateStage>().First(s => s.Code == StateStageCodes.SustNoAprobadaReintento).Id;
            }

            foreach (var blockedTeacherId in new[] { revokedTeacherId, inactiveTeacherId })
            {
                // 1. PreliminaryProject -> 403 Forbidden
                using (var apReq = CreateRequest(
                    HttpMethod.Patch,
                    $"/api/PreliminaryProject/{scenario.InscriptionAId}",
                    blockedTeacherId,
                    PermissionCodes.ProyectoGrado.N4PGPAR))
                {
                    apReq.Content = JsonContent.Create(new PreliminaryProjectPatchDto
                    {
                        IdStateStage = apConObsId,
                        Observations = "Intento evaluación docente revocado/inactivo"
                    });
                    (await client.SendAsync(apReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                }

                // 2. ProjectFinal -> 403 Forbidden
                using (var pfReq = CreateRequest(
                    HttpMethod.Patch,
                    $"/api/ProjectFinal/{scenario.InscriptionAId}",
                    blockedTeacherId,
                    PermissionCodes.ProyectoGrado.N4PGPPRR))
                {
                    pfReq.Content = JsonContent.Create(new ProjectFinalPatchDto
                    {
                        IdStateStage = pfObsId,
                        Observations = "Intento calificación PF docente revocado/inactivo"
                    });
                    (await client.SendAsync(pfReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                }

                // 3. ProjectPresentation -> 403 Forbidden
                using (var presReq = CreateRequest(
                    HttpMethod.Patch,
                    $"/api/ProjectPresentation/{scenario.InscriptionAId}",
                    blockedTeacherId,
                    PermissionCodes.ProyectoGrado.N4PGPSR))
                {
                    presReq.Content = JsonContent.Create(new ProjectPresentationPatchDto
                    {
                        IdStateStage = sustReintentoId,
                        Observations = "Intento calificación sustentación docente revocado/inactivo"
                    });
                    (await client.SendAsync(presReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                }
            }
        }
    }
}
