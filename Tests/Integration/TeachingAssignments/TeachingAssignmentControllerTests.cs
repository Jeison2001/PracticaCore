using System.Net;
using System.Net.Http.Json;
using Api.Responses;
using Application.Shared.DTOs.Proposals;
using Application.Shared.DTOs.TeachingAssignments;
using Domain.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tests.Integration.Utilities;
using Xunit;

namespace Tests.Integration.TeachingAssignments
{
    public class TeachingAssignmentControllerTests : IntegrationTestBase
    {
        public TeachingAssignmentControllerTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private async Task<(User Teacher, InscriptionModality InscriptionModality, TypeTeachingAssignment TypeTeaching)> SeedDataAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var identificationType = new IdentificationType { Code = "CC", Name = "Cedula", Description = "Cedula", StatusRegister = true };
            var faculty = new Faculty { Code = "ING", Name = "Ingenieria", StatusRegister = true };
            var program = new AcademicProgram { Code = "SIS", Name = "Sistemas", Faculty = faculty, StatusRegister = true };
            
            context.Set<IdentificationType>().Add(identificationType);
            context.Set<Faculty>().Add(faculty);
            context.Set<AcademicProgram>().Add(program);
            await context.SaveChangesAsync();

            var teacher = new User 
            { 
                FirstName = "Test", 
                LastName = "Teacher", 
                Email = $"teacher_{Guid.NewGuid()}@test.com", 
                Identification = Guid.NewGuid().ToString().Substring(0, 10),
                IdIdentificationType = identificationType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            
            var typeTeaching = new TypeTeachingAssignment { Name = "Director", Description = "Director de tesis", StatusRegister = true };
            
            var modality = new Modality { Name = "Pasantia", Description = "Pasantia", StatusRegister = true };
            var state = new StateInscription { Name = "Activo", Description = "Activo", StatusRegister = true };
            var period = new AcademicPeriod { Code = "2024-1", StartDate = DateTime.Now, EndDate = DateTime.Now.AddMonths(6), StatusRegister = true };
            
            context.Set<Modality>().Add(modality);
            context.Set<StateInscription>().Add(state);
            context.Set<AcademicPeriod>().Add(period);
            context.Set<User>().Add(teacher);
            context.Set<TypeTeachingAssignment>().Add(typeTeaching);
            await context.SaveChangesAsync();

            var inscriptionModality = new InscriptionModality 
            { 
                IdModality = modality.Id,
                IdStateInscription = state.Id,
                IdAcademicPeriod = period.Id,
                StatusRegister = true
            };
            
            context.Set<InscriptionModality>().Add(inscriptionModality);
            await context.SaveChangesAsync();

            // Habilitar el cargo para el docente (TeacherEnabledCargo) — requerido por CreateTeachingAssignmentCommandHandler
            context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
            {
                IdUser = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                StatusRegister = true
            });
            await context.SaveChangesAsync();

            return (teacher, inscriptionModality, typeTeaching);
        }

        [Fact]
        public async Task Create_ShouldReturnCreated_WhenDataIsValid()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                StatusRegister = true
            };

            // Act
            var response = await _client.PostAsJsonAsync("/api/TeachingAssignment", dto);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data!.IdInscriptionModality.Should().Be(dto.IdInscriptionModality);
            result.Data.IdTeacher.Should().Be(dto.IdTeacher);
        }

        [Fact]
        public async Task Create_ShouldReturnBadRequest_WhenCargoNotEnabledForTeacher()
        {
            // Arrange
            var (teacher, inscriptionModality, _) = await SeedDataAsync();

            // Cargo adicional que NO está habilitado para el docente
            int notEnabledCargoId;
            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var jurado = new TypeTeachingAssignment
                {
                    Code = "JURADO_EVALUADOR",
                    Name = "Jurado Evaluador",
                    Description = "Jurado",
                    MaxAssignments = 20,
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(jurado);
                await context.SaveChangesAsync();
                notEnabledCargoId = jurado.Id;
            }

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = notEnabledCargoId,
                StatusRegister = true
            };

            // Act
            var response = await _client.PostAsJsonAsync("/api/TeachingAssignment", dto);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("no tiene habilitado el cargo"));
        }

        [Fact]
        public async Task GetByIdInscription_ShouldReturnList_WhenExists()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            
            // Create existing assignment and ensure modality carries a valid catalog code
            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var modality = await context.Set<Modality>().FindAsync(inscriptionModality.IdModality);
                modality!.Code = ModalityCodes.PracticaAcademica;

                var assignment = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(assignment);
                await context.SaveChangesAsync();
            }

            // Act
            var response = await _client.GetAsync($"/api/TeachingAssignment/ByInscription/{inscriptionModality.Id}");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<TeachingAssignmentTeacherDto>>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data!.Should().HaveCountGreaterThan(0);
        }

        [Fact]
        public async Task Update_ShouldReturnOk_WhenDataIsValid()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int assignmentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var assignment = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(assignment);
                await context.SaveChangesAsync();
                assignmentId = assignment.Id;
            }

            var updateDto = new TeachingAssignmentDto
            {
                Id = assignmentId,
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                StatusRegister = false // Changing status
            };

            // Act
            var response = await _client.PutAsJsonAsync($"/api/TeachingAssignment/{assignmentId}", updateDto);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data!.StatusRegister.Should().BeFalse();
        }

        [Fact]
        public async Task GetAssignmentsByTeacherAndCargo_ReturnsAssignedProjectsWithModalityAndState()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();

            int assignmentId;
            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var assignment = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(assignment);
                await context.SaveChangesAsync();
                assignmentId = assignment.Id;
            }

            // Act
            var response = await _client.GetAsync($"/api/TeachingAssignment/ByTeacherAndCargo/{teacher.Id}/{typeTeaching.Id}");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<TeacherAssignedProjectDto>>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data.Should().ContainSingle(a => a.Id == assignmentId);

            var item = result.Data!.First(a => a.Id == assignmentId);
            item.IdInscriptionModality.Should().Be(inscriptionModality.Id);
            item.IdModality.Should().Be(inscriptionModality.IdModality);
            item.ModalityName.Should().Be("Pasantia");
            item.IdStateInscription.Should().Be(inscriptionModality.IdStateInscription);
            item.StateInscriptionName.Should().Be("Activo");
            item.IdTypeTeachingAssignment.Should().Be(typeTeaching.Id);
            item.CargoName.Should().Be("Director");
            item.StatusRegister.Should().BeTrue();
            item.RevocationDate.Should().BeNull();
        }

        [Fact]
        public async Task GetAssignmentsByTeacherAndCargo_FiltersRevokedByDefault_AndIncludesWhenRequested()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();

            int revokedAssignmentId;
            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var revoked = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    RevocationDate = DateTimeOffset.UtcNow,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(revoked);
                await context.SaveChangesAsync();
                revokedAssignmentId = revoked.Id;
            }

            // Act 1: Default (without includeRevoked)
            var response1 = await _client.GetAsync($"/api/TeachingAssignment/ByTeacherAndCargo/{teacher.Id}/{typeTeaching.Id}");
            response1.StatusCode.Should().Be(HttpStatusCode.OK);
            var result1 = await response1.Content.ReadFromJsonAsync<ApiResponse<List<TeacherAssignedProjectDto>>>();
            result1!.Data.Should().NotContain(a => a.Id == revokedAssignmentId);

            // Act 2: With includeRevoked = true
            var response2 = await _client.GetAsync($"/api/TeachingAssignment/ByTeacherAndCargo/{teacher.Id}/{typeTeaching.Id}?includeRevoked=true");
            response2.StatusCode.Should().Be(HttpStatusCode.OK);
            var result2 = await response2.Content.ReadFromJsonAsync<ApiResponse<List<TeacherAssignedProjectDto>>>();
            result2!.Data.Should().Contain(a => a.Id == revokedAssignmentId);
        }

        [Fact]
        public async Task GetAssignmentsByTeacherAndCargo_WithInvalidIds_ReturnsBadRequest()
        {
            var response = await _client.GetAsync("/api/TeachingAssignment/ByTeacherAndCargo/0/1");
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var response2 = await _client.GetAsync("/api/TeachingAssignment/ByTeacherAndCargo/1/0");
            response2.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task GetAssignmentsByTeacher_ReturnsCategorizedByCargo()
        {
            // Arrange
            var (teacher, inscriptionModality, typeDirector) = await SeedDataAsync();

            TypeTeachingAssignment typeAsesor;
            InscriptionModality inscription2;
            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                typeAsesor = new TypeTeachingAssignment { Code = "ASESOR", Name = "Asesor", Description = "Asesor", StatusRegister = true };
                context.Set<TypeTeachingAssignment>().Add(typeAsesor);

                inscription2 = new InscriptionModality
                {
                    IdModality = inscriptionModality.IdModality,
                    IdStateInscription = inscriptionModality.IdStateInscription,
                    IdAcademicPeriod = inscriptionModality.IdAcademicPeriod,
                    StatusRegister = true
                };
                context.Set<InscriptionModality>().Add(inscription2);
                await context.SaveChangesAsync();

                // Asignar docente como Director en inscriptionModality
                context.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeDirector.Id,
                    StatusRegister = true
                });

                // Asignar docente como Asesor en inscription2
                context.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = inscription2.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeAsesor.Id,
                    StatusRegister = true
                });

                await context.SaveChangesAsync();
            }

            // Act
            var response = await _client.GetAsync($"/api/TeachingAssignment/ByTeacher/{teacher.Id}");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();
            result.Should().NotBeNull();
            result!.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data.Should().HaveCount(2);

            var directorGroup = result.Data!.FirstOrDefault(g => g.IdTypeTeachingAssignment == typeDirector.Id);
            directorGroup.Should().NotBeNull();
            directorGroup!.CargoName.Should().Be("Director");
            directorGroup.ActiveAssignmentsCount.Should().Be(1);
            directorGroup.Assignments.Should().ContainSingle(p => p.IdInscriptionModality == inscriptionModality.Id);

            var asesorGroup = result.Data!.FirstOrDefault(g => g.IdTypeTeachingAssignment == typeAsesor.Id);
            asesorGroup.Should().NotBeNull();
            asesorGroup!.CargoName.Should().Be("Asesor");
            asesorGroup.ActiveAssignmentsCount.Should().Be(1);
            asesorGroup.Assignments.Should().ContainSingle(p => p.IdInscriptionModality == inscription2.Id);
        }

        [Fact]
        public async Task GetAssignmentsByTeacher_WithCargoFilter_ReturnsOnlyFilteredCargo()
        {
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                context.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
            }

            var response = await _client.GetAsync($"/api/TeachingAssignment/ByTeacher/{teacher.Id}?idCargo={typeTeaching.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();
            result!.Data.Should().ContainSingle(g => g.IdTypeTeachingAssignment == typeTeaching.Id);
        }

        [Fact]
        public async Task GetAssignmentsByTeacher_WithInvalidId_ReturnsBadRequest()
        {
            var response = await _client.GetAsync("/api/TeachingAssignment/ByTeacher/0");
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Create_AsStudentWithN3PGRP_ForcesUnconfirmed_DoesNotSendEmail_AndHidesFromTeacherQueries()
        {
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int studentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var student = new User
                {
                    FirstName = "Student",
                    LastName = "Proposer",
                    Email = $"student_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher.IdIdentificationType,
                    IdAcademicProgram = teacher.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(student);
                await context.SaveChangesAsync();
                studentId = student.Id;

                context.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdUser = studentId,
                    StatusRegister = true
                });

                var researchLine = new ResearchLine { Name = "Line " + Guid.NewGuid(), Description = "Desc", StatusRegister = true };
                context.Set<ResearchLine>().Add(researchLine);
                await context.SaveChangesAsync();

                var subLine = new ResearchSubLine { Name = "SubLine " + Guid.NewGuid(), Description = "Desc", IdResearchLine = researchLine.Id, StatusRegister = true };
                context.Set<ResearchSubLine>().Add(subLine);

                var stateStage = new StateStage { Name = "Stage " + Guid.NewGuid(), Code = "ST_" + Guid.NewGuid().ToString("N")[..6], StatusRegister = true };
                context.Set<StateStage>().Add(stateStage);
                await context.SaveChangesAsync();

                context.Set<Proposal>().Add(new Proposal
                {
                    Id = inscriptionModality.Id,
                    Title = "Student Proposal",
                    GeneralObjective = "Goal",
                    SpecificObjectives = new List<string> { "Obj 1" },
                    Description = "Desc",
                    IdResearchLine = researchLine.Id,
                    IdResearchSubLine = subLine.Id,
                    IdStateStage = stateStage.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
            }

            _factory.EnqueuedJobs.Clear();

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = true, // attempt to spoof committee confirmation
                StatusRegister = true
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment")
            {
                Content = JsonContent.Create(dto)
            };
            request.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N3PGRP);
            request.Headers.Add("X-Test-UserId", studentId.ToString());

            var response = await _client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var created = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            created!.Data!.IsConfirmed.Should().BeFalse();
            _factory.EnqueuedJobs.Should().NotContain(j => j.MethodName == "HandleTeachingAssignmentCreationAsync");

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await context.Set<TeachingAssignment>().FirstAsync(x => x.Id == created.Data.Id);
                persisted.IsConfirmed.Should().BeFalse();
            }

            using var byTeacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacher/{teacher.Id}");
            byTeacherReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N4PGPPR);
            byTeacherReq.Headers.Add("X-Test-UserId", teacher.Id.ToString());
            var byTeacherResp = await _client.SendAsync(byTeacherReq);
            byTeacherResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var byTeacherData = await byTeacherResp.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();
            byTeacherData!.Data.Should().BeEmpty();

            var proposalsByTeacherResp = await _client.GetAsync($"/api/Proposal/ByTeacher/{teacher.Id}?PageNumber=1&PageSize=10");
            proposalsByTeacherResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var proposalsByTeacher = await proposalsByTeacherResp.Content.ReadFromJsonAsync<ApiResponse<PaginatedResult<ProposalWithDetailsResponseDto>>>();
            proposalsByTeacher!.Data!.Items.Should().BeEmpty();
        }

        [Fact]
        public async Task Create_AsStudentForJuradoEvaluador_ReturnsBadRequest()
        {
            var (teacher, inscriptionModality, _) = await SeedDataAsync();
            int studentId;
            int juradoCargoId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var student = new User
                {
                    FirstName = "Student",
                    LastName = "JuradoTest",
                    Email = $"student_j_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher.IdIdentificationType,
                    IdAcademicProgram = teacher.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(student);

                var jurado = new TypeTeachingAssignment
                {
                    Code = "JURADO_EVALUADOR",
                    Name = "Jurado Evaluador",
                    Description = "Jurado",
                    MaxAssignments = 20,
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(jurado);
                await context.SaveChangesAsync();

                studentId = student.Id;
                juradoCargoId = jurado.Id;

                context.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdUser = studentId,
                    StatusRegister = true
                });
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacher.Id,
                    IdTypeTeachingAssignment = juradoCargoId,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
            }

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = juradoCargoId,
                StatusRegister = true
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment")
            {
                Content = JsonContent.Create(dto)
            };
            request.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N3PGRP);
            request.Headers.Add("X-Test-UserId", studentId.ToString());

            var response = await _client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Create_AsNonMemberStudent_ReturnsForbidden()
        {
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int nonMemberStudentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var outsider = new User
                {
                    FirstName = "Outsider",
                    LastName = "Student",
                    Email = $"outsider_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher.IdIdentificationType,
                    IdAcademicProgram = teacher.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(outsider);
                await context.SaveChangesAsync();
                nonMemberStudentId = outsider.Id;
            }

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                StatusRegister = true
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment")
            {
                Content = JsonContent.Create(dto)
            };
            request.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N3PGRP);
            request.Headers.Add("X-Test-UserId", nonMemberStudentId.ToString());

            var response = await _client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Update_AsCommitteeRatifiesStudentSuggestion_ConfirmsAndEnqueuesCreationEmail()
        {
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int assignmentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var suggestion = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    IsConfirmed = false,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(suggestion);
                await context.SaveChangesAsync();
                assignmentId = suggestion.Id;
            }

            _factory.EnqueuedJobs.Clear();

            var updateDto = new TeachingAssignmentDto
            {
                Id = assignmentId,
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = false,
                StatusRegister = true
            };

            var response = await _client.PutAsJsonAsync($"/api/TeachingAssignment/{assignmentId}", updateDto);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var updated = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            updated!.Data!.IsConfirmed.Should().BeTrue();
            _factory.EnqueuedJobs.Should().ContainSingle(j => j.MethodName == "HandleTeachingAssignmentCreationAsync");
            _factory.EnqueuedJobs.Should().NotContain(j => j.MethodName == "HandleTeachingAssignmentChangeAsync");

            var byTeacherResp = await _client.GetAsync($"/api/TeachingAssignment/ByTeacher/{teacher.Id}");
            byTeacherResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var groups = await byTeacherResp.Content.ReadFromJsonAsync<ApiResponse<List<TeacherCargoGroupDto>>>();
            groups!.Data.Should().ContainSingle();
        }

        [Fact]
        public async Task Create_SecondConfirmedJurado_AdvancesPreliminaryProjectToEnEvaluacion()
        {
            var (teacher1, inscriptionModality, _) = await SeedDataAsync();
            int teacher2Id;
            int juradoCargoId;
            int radicadoPendId;
            int enEvaluacionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var radicadoPend = context.Set<StateStage>().FirstOrDefault(s => s.Code == StateStageCodes.ApRadicadoPendAsigEval)
                    ?? new StateStage { Code = StateStageCodes.ApRadicadoPendAsigEval, Name = "Radicado Pend Asig Eval", StatusRegister = true };
                if (radicadoPend.Id == 0) context.Set<StateStage>().Add(radicadoPend);

                var enEvaluacion = context.Set<StateStage>().FirstOrDefault(s => s.Code == StateStageCodes.ApEnEvaluacion)
                    ?? new StateStage { Code = StateStageCodes.ApEnEvaluacion, Name = "En Evaluacion", StatusRegister = true };
                if (enEvaluacion.Id == 0) context.Set<StateStage>().Add(enEvaluacion);

                await context.SaveChangesAsync();
                radicadoPendId = radicadoPend.Id;
                enEvaluacionId = enEvaluacion.Id;

                var teacher2 = new User
                {
                    FirstName = "Second",
                    LastName = "Evaluator",
                    Email = $"teacher2_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher1.IdIdentificationType,
                    IdAcademicProgram = teacher1.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(teacher2);

                var jurado = context.Set<TypeTeachingAssignment>().FirstOrDefault(t => t.Code == "JURADO_EVALUADOR" && t.StatusRegister)
                    ?? new TypeTeachingAssignment
                    {
                        Code = "JURADO_EVALUADOR",
                        Name = "Jurado Evaluador",
                        Description = "Jurado",
                        MaxAssignments = 20,
                        StatusRegister = true
                    };
                if (jurado.Id == 0)
                    context.Set<TypeTeachingAssignment>().Add(jurado);

                await context.SaveChangesAsync();
                teacher2Id = teacher2.Id;
                juradoCargoId = jurado.Id;

                context.Set<TeacherEnabledCargo>().AddRange(
                    new TeacherEnabledCargo { IdUser = teacher1.Id, IdTypeTeachingAssignment = juradoCargoId, StatusRegister = true },
                    new TeacherEnabledCargo { IdUser = teacher2Id, IdTypeTeachingAssignment = juradoCargoId, StatusRegister = true });

                context.Set<PreliminaryProject>().Add(new PreliminaryProject
                {
                    Id = inscriptionModality.Id,
                    IdStateStage = radicadoPendId,
                    StatusRegister = true,
                    OperationRegister = "Seed"
                });
                await context.SaveChangesAsync();
            }

            var firstResp = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher1.Id,
                IdTypeTeachingAssignment = juradoCargoId,
                StatusRegister = true
            });
            firstResp.StatusCode.Should().Be(HttpStatusCode.Created);

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var projectAfterOne = await context.Set<PreliminaryProject>().FindAsync(inscriptionModality.Id);
                projectAfterOne!.IdStateStage.Should().Be(radicadoPendId);
            }

            var secondResp = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher2Id,
                IdTypeTeachingAssignment = juradoCargoId,
                StatusRegister = true
            });
            secondResp.StatusCode.Should().Be(HttpStatusCode.Created);

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var projectAfterTwo = await context.Set<PreliminaryProject>().FindAsync(inscriptionModality.Id);
                projectAfterTwo!.IdStateStage.Should().Be(enEvaluacionId);
            }
        }

        [Fact]
        public async Task GetAssignmentsByTeacher_AndByTeacherAndCargo_EnforceOwnershipWithoutManagementPermission()
        {
            var (teacher1, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int teacher2Id;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var teacher2 = new User
                {
                    FirstName = "Other",
                    LastName = "Teacher",
                    Email = $"other_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher1.IdIdentificationType,
                    IdAcademicProgram = teacher1.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(teacher2);
                await context.SaveChangesAsync();
                teacher2Id = teacher2.Id;

                context.Set<TeachingAssignment>().Add(new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher2Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
            }

            // Teacher 1 querying Teacher 2 with only review permission -> Forbid
            using var crossTeacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacher/{teacher2Id}");
            crossTeacherReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N4PGPPR);
            crossTeacherReq.Headers.Add("X-Test-UserId", teacher1.Id.ToString());
            (await _client.SendAsync(crossTeacherReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            using var crossCargoReq = new HttpRequestMessage(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacherAndCargo/{teacher2Id}/{typeTeaching.Id}");
            crossCargoReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N4PGPPR);
            crossCargoReq.Headers.Add("X-Test-UserId", teacher1.Id.ToString());
            (await _client.SendAsync(crossCargoReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // Teacher 2 querying self with only review permission -> OK
            using var selfReq = new HttpRequestMessage(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacher/{teacher2Id}");
            selfReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N4PGPPR);
            selfReq.Headers.Add("X-Test-UserId", teacher2Id.ToString());
            (await _client.SendAsync(selfReq)).StatusCode.Should().Be(HttpStatusCode.OK);

            // Committee/management user querying Teacher 2 -> OK
            using var committeeReq = new HttpRequestMessage(HttpMethod.Get, $"/api/TeachingAssignment/ByTeacherAndCargo/{teacher2Id}/{typeTeaching.Id}");
            committeeReq.Headers.Add("X-Test-Permissions", $"{PermissionCodes.ProyectoGrado.N4PGPPR},{PermissionCodes.ProyectoGrado.N4PGPPG}");
            committeeReq.Headers.Add("X-Test-UserId", teacher1.Id.ToString());
            (await _client.SendAsync(committeeReq)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Create_AsCoordinatorForPreviouslySuggestedAssignment_PromotesToConfirmedAndEnqueuesCreationEmail()
        {
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int studentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var student = new User
                {
                    FirstName = "Suggester",
                    LastName = "Student",
                    Email = $"suggester_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher.IdIdentificationType,
                    IdAcademicProgram = teacher.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(student);
                await context.SaveChangesAsync();
                studentId = student.Id;

                context.Set<UserInscriptionModality>().Add(new UserInscriptionModality
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdUser = studentId,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
            }

            var dto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = true,
                StatusRegister = true
            };

            // Step 1: Student suggests teacher -> unconfirmed, no email
            using var studentReq = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment")
            {
                Content = JsonContent.Create(dto)
            };
            studentReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N3PGRP);
            studentReq.Headers.Add("X-Test-UserId", studentId.ToString());

            var studentResp = await _client.SendAsync(studentReq);
            studentResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var suggested = await studentResp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            suggested!.Data!.IsConfirmed.Should().BeFalse();

            _factory.EnqueuedJobs.Clear();

            // Step 2: Coordinator POSTs same teacher/cargo -> promotes existing assignment idempotently & enqueues email
            var coordResp = await _client.PostAsJsonAsync("/api/TeachingAssignment", dto);
            coordResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var promoted = await coordResp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            promoted!.Data!.Id.Should().Be(suggested.Data.Id);
            promoted.Data.IsConfirmed.Should().BeTrue();
            _factory.EnqueuedJobs.Should().ContainSingle(j => j.MethodName == "HandleTeachingAssignmentCreationAsync");

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var matches = await context.Set<TeachingAssignment>()
                    .Where(x => x.IdInscriptionModality == inscriptionModality.Id &&
                                x.IdTeacher == teacher.Id &&
                                x.IdTypeTeachingAssignment == typeTeaching.Id &&
                                x.StatusRegister)
                    .ToListAsync();
                matches.Should().ContainSingle();
                matches[0].IsConfirmed.Should().BeTrue();
            }
        }

        [Fact]
        public async Task Update_ReassigningToTeacherWithoutEnabledCargo_ReturnsBadRequest()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int assignmentId;
            int otherTeacherId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var otherTeacher = new User
                {
                    FirstName = "Unenabled",
                    LastName = "Teacher",
                    Email = $"unenabled_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString("N")[..10],
                    IdIdentificationType = teacher.IdIdentificationType,
                    IdAcademicProgram = teacher.IdAcademicProgram,
                    StatusRegister = true
                };
                context.Set<User>().Add(otherTeacher);

                var assignment = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    IsConfirmed = true,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(assignment);
                await context.SaveChangesAsync();

                assignmentId = assignment.Id;
                otherTeacherId = otherTeacher.Id;
            }

            var updateDto = new TeachingAssignmentDto
            {
                Id = assignmentId,
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = otherTeacherId,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = true,
                StatusRegister = true
            };

            // Act
            var response = await _client.PutAsJsonAsync($"/api/TeachingAssignment/{assignmentId}", updateDto);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            payload.Should().NotBeNull();
            payload!.Success.Should().BeFalse();

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<TeachingAssignment>().FindAsync(assignmentId);
                persisted.Should().NotBeNull();
                persisted!.IdTeacher.Should().Be(teacher.Id);
            }
        }

        [Fact]
        public async Task Update_ReactivatingAssignmentWhenCargoDisabled_ReturnsBadRequest()
        {
            // Arrange
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int assignmentId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var enabledCargo = await context.Set<TeacherEnabledCargo>()
                    .FirstAsync(c => c.IdUser == teacher.Id && c.IdTypeTeachingAssignment == typeTeaching.Id);
                enabledCargo.StatusRegister = false;

                var assignment = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    IsConfirmed = true,
                    StatusRegister = false
                };
                context.Set<TeachingAssignment>().Add(assignment);
                await context.SaveChangesAsync();
                assignmentId = assignment.Id;
            }

            var reactivateDto = new TeachingAssignmentDto
            {
                Id = assignmentId,
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = true,
                StatusRegister = true
            };

            // Act
            var response = await _client.PutAsJsonAsync($"/api/TeachingAssignment/{assignmentId}", reactivateDto);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            payload.Should().NotBeNull();
            payload!.Success.Should().BeFalse();

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var persisted = await verifyContext.Set<TeachingAssignment>().FindAsync(assignmentId);
                persisted.Should().NotBeNull();
                persisted!.StatusRegister.Should().BeFalse();
            }
        }

        [Fact]
        public async Task ConfirmSuggestion_WhenCalledConcurrently_ConfirmsAndNotifiesOnlyOnce_AndEnforcesMaxAssignmentsAtomically()
        {
            // Parte A: Confirmación concurrente de una sugerencia previa (IsConfirmed = false) -> notifica solo 1 vez
            var (teacher, inscriptionModality, typeTeaching) = await SeedDataAsync();
            int suggestionId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var suggestion = new TeachingAssignment
                {
                    IdInscriptionModality = inscriptionModality.Id,
                    IdTeacher = teacher.Id,
                    IdTypeTeachingAssignment = typeTeaching.Id,
                    IsConfirmed = false,
                    StatusRegister = true
                };
                context.Set<TeachingAssignment>().Add(suggestion);
                await context.SaveChangesAsync();
                suggestionId = suggestion.Id;
            }

            _factory.EnqueuedJobs.Clear();

            var confirmDto = new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionModality.Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = typeTeaching.Id,
                IsConfirmed = true,
                StatusRegister = true
            };

            var confirmTasks = new[]
            {
                _client.PostAsJsonAsync("/api/TeachingAssignment", confirmDto),
                _client.PostAsJsonAsync("/api/TeachingAssignment", confirmDto)
            };
            var confirmResponses = await Task.WhenAll(confirmTasks);

            foreach (var resp in confirmResponses)
            {
                resp.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.OK);
                var body = await resp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                body.Should().NotBeNull();
                body!.Success.Should().BeTrue();
                body.Data.Should().NotBeNull();
                body.Data!.Id.Should().Be(suggestionId);
                body.Data.IsConfirmed.Should().BeTrue();
            }

            _factory.EnqueuedJobs.Count(j => j.MethodName == "HandleTeachingAssignmentCreationAsync").Should().Be(1);

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var matches = await context.Set<TeachingAssignment>()
                    .Where(x => x.IdInscriptionModality == inscriptionModality.Id &&
                                x.IdTeacher == teacher.Id &&
                                x.IdTypeTeachingAssignment == typeTeaching.Id &&
                                x.StatusRegister)
                    .ToListAsync();
                matches.Should().ContainSingle();
                matches[0].IsConfirmed.Should().BeTrue();
            }

            // Parte B: MaxAssignments = 1 bajo dos POST concurrentes en inscripciones distintas -> 1 OK y 1 BadRequest
            int limitedCargoId;
            int inscription1Id;
            int inscription2Id;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var limitedCargo = new TypeTeachingAssignment
                {
                    Code = "DIR_CONC_" + Guid.NewGuid().ToString("N")[..6],
                    Name = "Director Concurrencia",
                    Description = "Cargo con cupo 1",
                    MaxAssignments = 1,
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(limitedCargo);
                await context.SaveChangesAsync();
                limitedCargoId = limitedCargo.Id;

                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacher.Id,
                    IdTypeTeachingAssignment = limitedCargoId,
                    StatusRegister = true
                });

                var insc1 = new InscriptionModality
                {
                    IdModality = inscriptionModality.IdModality,
                    IdStateInscription = inscriptionModality.IdStateInscription,
                    IdAcademicPeriod = inscriptionModality.IdAcademicPeriod,
                    StatusRegister = true
                };
                var insc2 = new InscriptionModality
                {
                    IdModality = inscriptionModality.IdModality,
                    IdStateInscription = inscriptionModality.IdStateInscription,
                    IdAcademicPeriod = inscriptionModality.IdAcademicPeriod,
                    StatusRegister = true
                };
                context.Set<InscriptionModality>().AddRange(insc1, insc2);
                await context.SaveChangesAsync();

                inscription1Id = insc1.Id;
                inscription2Id = insc2.Id;
            }

            _factory.EnqueuedJobs.Clear();

            var quotaTask1 = _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscription1Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = limitedCargoId,
                IsConfirmed = true,
                StatusRegister = true
            });
            var quotaTask2 = _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscription2Id,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = limitedCargoId,
                IsConfirmed = true,
                StatusRegister = true
            });

            var quotaResponses = await Task.WhenAll(quotaTask1, quotaTask2);

            quotaResponses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
            quotaResponses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).Should().Be(1);

            var failedResp = quotaResponses.First(r => r.StatusCode == HttpStatusCode.BadRequest);
            var failedBody = await failedResp.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
            failedBody.Should().NotBeNull();
            failedBody!.Success.Should().BeFalse();
            failedBody.Errors.Should().Contain(e => e.Contains("El docente ya tiene el máximo permitido"));

            _factory.EnqueuedJobs.Count(j => j.MethodName == "HandleTeachingAssignmentCreationAsync").Should().Be(1);

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var activeConfirmedCount = await context.Set<TeachingAssignment>()
                    .CountAsync(x => x.IdTeacher == teacher.Id &&
                                     x.IdTypeTeachingAssignment == limitedCargoId &&
                                     x.StatusRegister &&
                                     x.RevocationDate == null &&
                                     x.IsConfirmed);
                activeConfirmedCount.Should().Be(1);
            }
        }

        [Fact]
        public async Task StudentPreselection_OfAsesor_IsBlockedInProyectoGrado_AndAllowedInEmprendimiento()
        {
            int pgInscriptionId;
            int empInscriptionId;
            int studentPgId;
            int studentEmpId;
            int teacherId;
            int asesorTypeId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var idType = context.Set<IdentificationType>().FirstOrDefault(x => x.Code == "CC")
                    ?? new IdentificationType { Code = "CC", Name = "Cedula", StatusRegister = true };
                if (idType.Id == 0) context.Set<IdentificationType>().Add(idType);

                var faculty = new Faculty { Code = "ING_AS", Name = "Ingenieria", StatusRegister = true };
                var program = new AcademicProgram { Code = "SIS_AS", Name = "Sistemas", Faculty = faculty, StatusRegister = true };
                context.Set<Faculty>().Add(faculty);
                context.Set<AcademicProgram>().Add(program);

                var pgModality = context.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.ProyectoGrado)
                    ?? new Modality { Code = ModalityCodes.ProyectoGrado, Name = "Proyecto de Grado", MaxStudents = 2, StatusRegister = true };
                if (pgModality.Id == 0) context.Set<Modality>().Add(pgModality);

                var empModality = context.Set<Modality>().FirstOrDefault(x => x.Code == ModalityCodes.Emprendimiento)
                    ?? new Modality { Code = ModalityCodes.Emprendimiento, Name = "Emprendimiento", MaxStudents = 2, StatusRegister = true };
                if (empModality.Id == 0) context.Set<Modality>().Add(empModality);

                var state = new StateInscription { Code = "APR_AS_" + Guid.NewGuid().ToString("N")[..4], Name = "Aprobado", StatusRegister = true };
                var period = new AcademicPeriod { Code = "2026-2-AS", StartDate = DateTimeOffset.UtcNow, EndDate = DateTimeOffset.UtcNow.AddMonths(5), StatusRegister = true };
                var asesorType = context.Set<TypeTeachingAssignment>().FirstOrDefault(x => x.Code == "ASESOR")
                    ?? new TypeTeachingAssignment { Code = "ASESOR", Name = "Asesor", StatusRegister = true };
                if (asesorType.Id == 0) context.Set<TypeTeachingAssignment>().Add(asesorType);

                context.Set<StateInscription>().Add(state);
                context.Set<AcademicPeriod>().Add(period);
                await context.SaveChangesAsync();

                var suffix = Guid.NewGuid().ToString("N")[..6];
                var studentPg = new User
                {
                    FirstName = "EstPG",
                    LastName = "Test",
                    Email = $"estpg.{suffix}@test.com",
                    Identification = "510" + suffix,
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                var studentEmp = new User
                {
                    FirstName = "EstEmp",
                    LastName = "Test",
                    Email = $"estemp.{suffix}@test.com",
                    Identification = "520" + suffix,
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                var teacher = new User
                {
                    FirstName = "DocAsesor",
                    LastName = "Test",
                    Email = $"docasesor.{suffix}@test.com",
                    Identification = "530" + suffix,
                    IdIdentificationType = idType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                context.Set<User>().AddRange(studentPg, studentEmp, teacher);
                await context.SaveChangesAsync();

                var pgInsc = new InscriptionModality { IdModality = pgModality.Id, IdStateInscription = state.Id, IdAcademicPeriod = period.Id, StatusRegister = true };
                var empInsc = new InscriptionModality { IdModality = empModality.Id, IdStateInscription = state.Id, IdAcademicPeriod = period.Id, StatusRegister = true };
                context.Set<InscriptionModality>().AddRange(pgInsc, empInsc);
                await context.SaveChangesAsync();

                context.Set<UserInscriptionModality>().AddRange(
                    new UserInscriptionModality { IdInscriptionModality = pgInsc.Id, IdUser = studentPg.Id, IsConfirmed = true, StatusRegister = true },
                    new UserInscriptionModality { IdInscriptionModality = empInsc.Id, IdUser = studentEmp.Id, IsConfirmed = true, StatusRegister = true });

                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacher.Id,
                    IdTypeTeachingAssignment = asesorType.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();

                pgInscriptionId = pgInsc.Id;
                empInscriptionId = empInsc.Id;
                studentPgId = studentPg.Id;
                studentEmpId = studentEmp.Id;
                teacherId = teacher.Id;
                asesorTypeId = asesorType.Id;
            }

            // 1. Estudiante en PROYECTO_GRADO intentando preseleccionar ASESOR -> 400 BadRequest
            using (var pgReq = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment"))
            {
                pgReq.Headers.Add("X-Test-UserId", studentPgId.ToString());
                pgReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N3PGRP);
                pgReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = pgInscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = false,
                    StatusRegister = true
                });

                var pgRes = await _client.SendAsync(pgReq);
                pgRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var body = await pgRes.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                body!.Errors.Should().Contain("En Proyecto de Grado los estudiantes solo pueden preseleccionar Director o Co-Director; el Asesor es asignado por el comité.");
            }

            // 2. Estudiante en EMPRENDIMIENTO preseleccionando ASESOR -> 201 Created (permitido)
            using (var empReq = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment"))
            {
                empReq.Headers.Add("X-Test-UserId", studentEmpId.ToString());
                empReq.Headers.Add("X-Test-Permissions", PermissionCodes.Emprendimiento.N2EMR);
                empReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = empInscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = false,
                    StatusRegister = true
                });

                var empRes = await _client.SendAsync(empReq);
                empRes.StatusCode.Should().Be(HttpStatusCode.Created);
                var body = await empRes.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                body!.Data!.IsConfirmed.Should().BeFalse();
            }

            // 3. Comité (N4PGPPA) asignando ASESOR confirmado en PROYECTO_GRADO -> 201 Created
            using (var committeeReq = new HttpRequestMessage(HttpMethod.Post, "/api/TeachingAssignment"))
            {
                committeeReq.Headers.Add("X-Test-UserId", "999");
                committeeReq.Headers.Add("X-Test-Permissions", PermissionCodes.ProyectoGrado.N4PGPPA);
                committeeReq.Content = JsonContent.Create(new TeachingAssignmentDto
                {
                    IdInscriptionModality = pgInscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = true,
                    StatusRegister = true
                });

                var committeeRes = await _client.SendAsync(committeeReq);
                committeeRes.StatusCode.Should().Be(HttpStatusCode.Created);
                var body = await committeeRes.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                body!.Data!.IsConfirmed.Should().BeTrue();
            }
        }
    }
}
