using System.Net;
using System.Net.Http.Json;
using Api.Responses;
using Application.Shared.DTOs;
using Application.Shared.DTOs.Entrepreneurships;
using Application.Shared.DTOs.TeachingAssignments;
using Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Infrastructure.Data;

namespace Tests.Integration.Entrepreneurships
{
    /// <summary>
    /// Flujo de metadatos de iniciativa y respaldo textual del Asesor Temático:
    /// el estudiante miembro puede registrar Título/Sector/Asesor Metodológico
    /// (sin cambio de estado), nadie puede hacerlo en fase cerrada y el nombre
    /// del Asesor Temático se sincroniza al confirmar/revocar el cargo ASESOR.
    /// </summary>
    public class EntrepreneurshipMetadataPatchTests : IntegrationTestBase
    {
        public EntrepreneurshipMetadataPatchTests(CustomWebApplicationFactory factory) : base(factory)
        {
        }

        private async Task<(int StudentId, int InscriptionId, int OpenStateId, int FinalStateId)> SeedEntrepreneurshipAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var identificationType = new IdentificationType { Code = "CC" + Guid.NewGuid().ToString().Substring(0, 4), Name = "Cedula", Description = "Cedula", StatusRegister = true };
            var faculty = new Faculty { Code = "ING" + Guid.NewGuid().ToString().Substring(0, 4), Name = "Ingenieria", StatusRegister = true };
            var program = new AcademicProgram { Code = "SIS" + Guid.NewGuid().ToString().Substring(0, 4), Name = "Sistemas", Faculty = faculty, StatusRegister = true };
            context.Set<IdentificationType>().Add(identificationType);
            context.Set<Faculty>().Add(faculty);
            context.Set<AcademicProgram>().Add(program);

            var student = new User
            {
                FirstName = "Estudiante",
                LastName = "Emprendedor",
                Email = $"student_{Guid.NewGuid()}@test.com",
                Identification = Guid.NewGuid().ToString().Substring(0, 10),
                IdIdentificationType = identificationType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            context.Set<User>().Add(student);

            var modality = new Modality
            {
                Name = "Emprendimiento " + Guid.NewGuid(),
                Description = "Emprendimiento",
                Code = "EMPRENDIMIENTO",
                StatusRegister = true
            };
            context.Set<Modality>().Add(modality);

            var stageModality = new StageModality
            {
                Name = "EMP Fase Propuesta " + Guid.NewGuid(),
                Code = "EMP_FASE_PROPUESTA_" + Guid.NewGuid().ToString().Substring(0, 4),
                Modality = modality,
                StatusRegister = true
            };
            context.Set<StageModality>().Add(stageModality);
            await context.SaveChangesAsync();

            var openState = new StateStage
            {
                IdStageModality = stageModality.Id,
                Code = "EMP_PROP_PENDIENTE_" + Guid.NewGuid().ToString().Substring(0, 4),
                Name = "Pendiente Radicacion Propuesta",
                StatusRegister = true
            };
            var finalState = new StateStage
            {
                IdStageModality = stageModality.Id,
                Code = "EMP_PROP_APROBADO_" + Guid.NewGuid().ToString().Substring(0, 4),
                Name = "Propuesta Aprobada",
                IsFinalStateForStage = true,
                IsFinalStateForModalityOverall = true,
                StatusRegister = true
            };
            context.Set<StateStage>().Add(openState);
            context.Set<StateStage>().Add(finalState);

            var state = new StateInscription { Name = "Activo " + Guid.NewGuid(), Description = "Activo", StatusRegister = true };
            var period = new AcademicPeriod { Code = "2026-" + Guid.NewGuid().ToString().Substring(0, 4), StartDate = DateTime.Now, EndDate = DateTime.Now.AddMonths(6), StatusRegister = true };
            context.Set<StateInscription>().Add(state);
            context.Set<AcademicPeriod>().Add(period);
            await context.SaveChangesAsync();

            var inscription = new InscriptionModality
            {
                IdModality = modality.Id,
                IdStateInscription = state.Id,
                IdAcademicPeriod = period.Id,
                StatusRegister = true
            };
            context.Set<InscriptionModality>().Add(inscription);
            await context.SaveChangesAsync();

            context.Set<UserInscriptionModality>().Add(new UserInscriptionModality
            {
                IdInscriptionModality = inscription.Id,
                IdUser = student.Id,
                IsConfirmed = true,
                StatusRegister = true
            });

            var entrepreneurship = new Entrepreneurship
            {
                Id = inscription.Id,
                IdStateStage = openState.Id,
                StatusRegister = true
            };
            context.Set<Entrepreneurship>().Add(entrepreneurship);
            await context.SaveChangesAsync();

            return (student.Id, inscription.Id, openState.Id, finalState.Id);
        }

        [Fact]
        public async Task Patch_StudentMember_UpdatesInitiativeMetadataWithoutStateChange()
        {
            var (studentId, inscriptionId, openStateId, _) = await SeedEntrepreneurshipAsync();

            _client.DefaultRequestHeaders.Add("X-Test-UserId", studentId.ToString());
            _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

            var response = await _client.PatchAsJsonAsync($"/api/Entrepreneurship/{inscriptionId}", new
            {
                initiativeTitle = "Plataforma de logistica rural",
                economicSector = "Tecnologia"
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<EntrepreneurshipDto>>();
            result!.Data.InitiativeTitle.Should().Be("Plataforma de logistica rural");
            result.Data.EconomicSector.Should().Be("Tecnologia");

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var stored = context.Set<Entrepreneurship>().Find(inscriptionId);
                stored.Should().NotBeNull();
                stored!.InitiativeTitle.Should().Be("Plataforma de logistica rural");
                stored.IdStateStage.Should().Be(openStateId);
            }
        }

        [Fact]
        public async Task Patch_NonMemberUser_CannotUpdateMetadata()
        {
            var (_, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            _client.DefaultRequestHeaders.Add("X-Test-UserId", "9999");
            _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

            var response = await _client.PatchAsJsonAsync($"/api/Entrepreneurship/{inscriptionId}", new
            {
                initiativeTitle = "Intento ajeno"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Patch_StudentMember_CannotSelfApproveState()
        {
            var (studentId, inscriptionId, _, finalStateId) = await SeedEntrepreneurshipAsync();

            _client.DefaultRequestHeaders.Add("X-Test-UserId", studentId.ToString());
            _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

            var response = await _client.PatchAsJsonAsync($"/api/Entrepreneurship/{inscriptionId}", new
            {
                idStateStage = finalStateId
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Patch_MetadataBlocked_WhenStageIsFinal()
        {
            var (_, inscriptionId, _, finalStateId) = await SeedEntrepreneurshipAsync();

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var stored = context.Set<Entrepreneurship>().Find(inscriptionId);
                stored!.IdStateStage = finalStateId;
                await context.SaveChangesAsync();
            }

            var response = await _client.PatchAsJsonAsync($"/api/Entrepreneurship/{inscriptionId}", new
            {
                initiativeTitle = "Cambio tardio"
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task CreateConfirmedAsesor_SyncsThematicAdvisorName_AndRevocationClearsIt()
        {
            var (_, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var identificationType = context.Set<IdentificationType>().First();
            var program = context.Set<AcademicProgram>().First();

            var teacher = new User
            {
                FirstName = "Juan",
                LastName = "Asesor",
                Email = $"asesor_{Guid.NewGuid()}@test.com",
                Identification = Guid.NewGuid().ToString().Substring(0, 10),
                IdIdentificationType = identificationType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            context.Set<User>().Add(teacher);

            var asesorType = new TypeTeachingAssignment
            {
                Name = "Asesor Tematico",
                Description = "Asesor Tematico",
                Code = "ASESOR",
                StatusRegister = true
            };
            context.Set<TypeTeachingAssignment>().Add(asesorType);
            await context.SaveChangesAsync();

            context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
            {
                IdUser = teacher.Id,
                IdTypeTeachingAssignment = asesorType.Id,
                StatusRegister = true
            });
            await context.SaveChangesAsync();
            var teacherId = teacher.Id;
            var asesorTypeId = asesorType.Id;

            var createResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionId,
                IdTeacher = teacherId,
                IdTypeTeachingAssignment = asesorTypeId,
                IsConfirmed = true,
                StatusRegister = true
            });
            createResponse.StatusCode.Should().Be(HttpStatusCode.Created);

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var stored = verifyContext.Set<Entrepreneurship>().Find(inscriptionId)!;
                stored.ThematicAdvisorName.Should().Be("Juan Asesor");

                var assignmentId = verifyContext.Set<TeachingAssignment>()
                    .First(x => x.IdInscriptionModality == inscriptionId && x.IdTeacher == teacherId).Id;

                var revokeResponse = await _client.PatchAsJsonAsync($"/api/TeachingAssignment/{assignmentId}/status",
                    new UpdateStatusRequestDto
                    {
                        StatusRegister = false,
                        IdUserUpdateAt = 1,
                        OperationRegister = "TEST_REVOKE"
                    });
                revokeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var finalScope = _factory.Services.CreateScope())
            {
                var finalContext = finalScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var cleared = finalContext.Set<Entrepreneurship>().Find(inscriptionId)!;
                cleared.ThematicAdvisorName.Should().BeNull();
            }
        }

        [Fact]
        public async Task StudentMember_CanSuggestUnconfirmedAsesor_AndCommitteePromotesIt()
        {
            var (studentId, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var identificationType = context.Set<IdentificationType>().First();
                var program = context.Set<AcademicProgram>().First();

                var teacher = new User
                {
                    FirstName = "Maria",
                    LastName = "Temática",
                    Email = $"asesor_sug_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString().Substring(0, 10),
                    IdIdentificationType = identificationType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                context.Set<User>().Add(teacher);
                var asesorType = new TypeTeachingAssignment
                {
                    Name = "Asesor Tematico Sugerido",
                    Description = "Asesor",
                    Code = "ASESOR",
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(asesorType);
                await context.SaveChangesAsync();
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacher.Id,
                    IdTypeTeachingAssignment = asesorType.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
                var teacherId = teacher.Id;
                var asesorTypeId = asesorType.Id;

                // El estudiante miembro sugiere al Asesor Temático (sin confirmar).
                _client.DefaultRequestHeaders.Add("X-Test-UserId", studentId.ToString());
                _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

                var suggestResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
                {
                    IdInscriptionModality = inscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = false,
                    StatusRegister = true
                });
                suggestResponse.StatusCode.Should().Be(HttpStatusCode.Created);
                var suggested = await suggestResponse.Content.ReadFromJsonAsync<ApiResponse<TeachingAssignmentDto>>();
                suggested!.Data.IsConfirmed.Should().BeFalse();

                // El comité confirma la sugerencia (promoción de la existente).
                _client.DefaultRequestHeaders.Remove("X-Test-UserId");
                _client.DefaultRequestHeaders.Remove("X-Test-Permissions");

                var confirmResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
                {
                    IdInscriptionModality = inscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = true,
                    StatusRegister = true
                });
                confirmResponse.StatusCode.Should().Be(HttpStatusCode.Created);
            }

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

                // La sugerencia no fija el respaldo textual; la confirmación sí.
                var promoted = verifyContext.Set<Entrepreneurship>().Find(inscriptionId)!;
                promoted.ThematicAdvisorName.Should().Be("Maria Temática");

                var assignment = verifyContext.Set<TeachingAssignment>()
                    .First(x => x.IdInscriptionModality == inscriptionId && x.IsConfirmed);
                assignment.IsConfirmed.Should().BeTrue();
            }
        }

        [Fact]
        public async Task StudentNonMember_CannotSuggestAsesor()
        {
            var (_, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var identificationType = context.Set<IdentificationType>().First();
            var program = context.Set<AcademicProgram>().First();

            var teacher = new User
            {
                FirstName = "Pedro",
                LastName = "Docente",
                Email = $"asesor_nm_{Guid.NewGuid()}@test.com",
                Identification = Guid.NewGuid().ToString().Substring(0, 10),
                IdIdentificationType = identificationType.Id,
                IdAcademicProgram = program.Id,
                StatusRegister = true
            };
            context.Set<User>().Add(teacher);
            var asesorType = new TypeTeachingAssignment
            {
                Name = "Asesor Tematico No Miembro",
                Description = "Asesor",
                Code = "ASESOR",
                StatusRegister = true
            };
            context.Set<TypeTeachingAssignment>().Add(asesorType);
            await context.SaveChangesAsync();
            context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
            {
                IdUser = teacher.Id,
                IdTypeTeachingAssignment = asesorType.Id,
                StatusRegister = true
            });
            await context.SaveChangesAsync();

            _client.DefaultRequestHeaders.Add("X-Test-UserId", "9999");
            _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

            var response = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionId,
                IdTeacher = teacher.Id,
                IdTypeTeachingAssignment = asesorType.Id,
                IsConfirmed = false,
                StatusRegister = true
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task StudentMember_CanSuggestMethodologicalAdvisor_WithFlag_AndItDoesNotSyncThematicName()
        {
            var (studentId, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            int teacherId;
            int asesorTypeId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var identificationType = context.Set<IdentificationType>().First();
                var program = context.Set<AcademicProgram>().First();

                var teacher = new User
                {
                    FirstName = "Ana",
                    LastName = "Metodologica",
                    Email = $"metod_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString().Substring(0, 10),
                    IdIdentificationType = identificationType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                context.Set<User>().Add(teacher);
                var asesorType = new TypeTeachingAssignment
                {
                    Name = "Asesor Metodologico " + Guid.NewGuid().ToString().Substring(0, 4),
                    Description = "Asesor",
                    Code = "ASESOR",
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(asesorType);
                await context.SaveChangesAsync();
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = teacher.Id,
                    IdTypeTeachingAssignment = asesorType.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
                teacherId = teacher.Id;
                asesorTypeId = asesorType.Id;

                _client.DefaultRequestHeaders.Add("X-Test-UserId", studentId.ToString());
                _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N2EMR");

                var suggestResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
                {
                    IdInscriptionModality = inscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = false,
                    EsMetodologico = true,
                    StatusRegister = true
                });
                suggestResponse.StatusCode.Should().Be(HttpStatusCode.Created);

                _client.DefaultRequestHeaders.Remove("X-Test-UserId");
                _client.DefaultRequestHeaders.Remove("X-Test-Permissions");
                _client.DefaultRequestHeaders.Add("X-Test-UserId", "1");
                _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N3EMSGA");

                var confirmResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
                {
                    IdInscriptionModality = inscriptionId,
                    IdTeacher = teacherId,
                    IdTypeTeachingAssignment = asesorTypeId,
                    IsConfirmed = true,
                    EsMetodologico = true,
                    StatusRegister = true
                });
                confirmResponse.StatusCode.Should().Be(HttpStatusCode.Created);
            }

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

                var assignment = verifyContext.Set<TeachingAssignment>()
                    .First(x => x.IdInscriptionModality == inscriptionId);
                assignment.EsMetodologico.Should().BeTrue();
                assignment.IsConfirmed.Should().BeTrue();

                var stored = verifyContext.Set<Entrepreneurship>().Find(inscriptionId)!;
                stored.ThematicAdvisorName.Should().BeNull();
            }
        }

        [Fact]
        public async Task ConfirmingThematicAdvisor_StillSyncsName_AlongsideMethodological()
        {
            var (_, inscriptionId, _, _) = await SeedEntrepreneurshipAsync();

            int thematicTeacherId;
            int methodologicalTeacherId;
            int asesorTypeId;

            using (var scope = _factory.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var identificationType = context.Set<IdentificationType>().First();
                var program = context.Set<AcademicProgram>().First();

                var asesorType = new TypeTeachingAssignment
                {
                    Name = "Asesor Dual " + Guid.NewGuid().ToString().Substring(0, 4),
                    Description = "Asesor",
                    Code = "ASESOR",
                    StatusRegister = true
                };
                context.Set<TypeTeachingAssignment>().Add(asesorType);

                var tematico = new User
                {
                    FirstName = "Juan",
                    LastName = "Tematico",
                    Email = $"tematico_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString().Substring(0, 10),
                    IdIdentificationType = identificationType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                var metodologico = new User
                {
                    FirstName = "Ana",
                    LastName = "Metodologica",
                    Email = $"metod2_{Guid.NewGuid()}@test.com",
                    Identification = Guid.NewGuid().ToString().Substring(0, 10),
                    IdIdentificationType = identificationType.Id,
                    IdAcademicProgram = program.Id,
                    StatusRegister = true
                };
                context.Set<User>().Add(tematico);
                context.Set<User>().Add(metodologico);
                await context.SaveChangesAsync();
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = tematico.Id,
                    IdTypeTeachingAssignment = asesorType.Id,
                    StatusRegister = true
                });
                context.Set<TeacherEnabledCargo>().Add(new TeacherEnabledCargo
                {
                    IdUser = metodologico.Id,
                    IdTypeTeachingAssignment = asesorType.Id,
                    StatusRegister = true
                });
                await context.SaveChangesAsync();
                thematicTeacherId = tematico.Id;
                methodologicalTeacherId = metodologico.Id;
                asesorTypeId = asesorType.Id;
            }

            _client.DefaultRequestHeaders.Add("X-Test-UserId", "1");
            _client.DefaultRequestHeaders.Add("X-Test-Permissions", "N3EMSGA");

            var metodologicoResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionId,
                IdTeacher = methodologicalTeacherId,
                IdTypeTeachingAssignment = asesorTypeId,
                IsConfirmed = true,
                EsMetodologico = true,
                StatusRegister = true
            });
            metodologicoResponse.StatusCode.Should().Be(HttpStatusCode.Created);

            var tematicoResponse = await _client.PostAsJsonAsync("/api/TeachingAssignment", new TeachingAssignmentDto
            {
                IdInscriptionModality = inscriptionId,
                IdTeacher = thematicTeacherId,
                IdTypeTeachingAssignment = asesorTypeId,
                IsConfirmed = true,
                EsMetodologico = false,
                StatusRegister = true
            });
            tematicoResponse.StatusCode.Should().Be(HttpStatusCode.Created);

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

                var assignments = verifyContext.Set<TeachingAssignment>()
                    .Where(x => x.IdInscriptionModality == inscriptionId).ToList();
                assignments.Should().HaveCount(2);
                assignments.Count(a => a.EsMetodologico && a.IsConfirmed).Should().Be(1);
                assignments.Count(a => !a.EsMetodologico && a.IsConfirmed).Should().Be(1);

                var stored = verifyContext.Set<Entrepreneurship>().Find(inscriptionId)!;
                stored.ThematicAdvisorName.Should().Be("Juan Tematico");
            }
        }
    }
}
