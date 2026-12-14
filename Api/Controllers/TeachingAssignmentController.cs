using Api.Authorization;
using Api.Responses;
using Application.Shared.Commands.TeachingAssignments;
using Application.Shared.DTOs;
using Application.Shared.DTOs.TeachingAssignments;
using Application.Shared.Queries.TeachingAssignments;
using Domain.Common;
using Domain.Common.Auth;
using Domain.Common.Extensions;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Controlador de Asignaciones Docentes. Override Create/Update del GenericController
    /// para usar CreateTeachingAssignmentCommand (valida MaxAssignments por docente)
    /// y UpdateTeachingAssignmentCommand (notifica al docente anterior en reassignments).
    /// GetByInscription retorna docentes asignados a una inscripción.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class TeachingAssignmentController : GenericController<TeachingAssignment, int, TeachingAssignmentDto>
    {
        private readonly IMediator _mediator;
        public TeachingAssignmentController(IMediator mediator) : base(mediator)
        {
            _mediator = mediator;
        }

        [Authorize]
        [HttpGet("ByInscription/{id}")]
        [ProducesResponseType(typeof(ApiResponse<List<TeachingAssignmentTeacherDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByIdInscription(int id, bool? status = null)
        {
            var result = await _mediator.Send(new GetTeachingAssignmentsByProposalIdQuery(id, status, User.GetCurrentUserInfo()));
            return Ok(new ApiResponse<List<TeachingAssignmentTeacherDto>> { Success = true, Data = result });
        }

        /// <summary>
        /// Obtiene las asignaciones y proyectos de un docente categorizados por cargo docente (Director, Co-Director, Asesor, Jurado).
        /// </summary>
        /// <param name="idTeacher">ID del docente (User)</param>
        /// <param name="idCargo">ID opcional del cargo para filtrar únicamente ese cargo</param>
        /// <param name="includeRevoked">Indica si se deben incluir asignaciones revocadas (por defecto false)</param>
        private static readonly HashSet<string> TeacherReadAllPermissions = new(StringComparer.OrdinalIgnoreCase)
        {
            PermissionCodes.Configuraciones.N3CFSU,
            PermissionCodes.ProyectoGrado.N4PGPPA,
            PermissionCodes.ProyectoGrado.N4PGPAA,
            PermissionCodes.PracticaAcademica.N4PAF0PA,
            PermissionCodes.ProyectoGrado.N4PGPPG,
            PermissionCodes.ProyectoGrado.N4PGPAG,
            PermissionCodes.ProyectoGrado.N4PGPPRG,
            PermissionCodes.ProyectoGrado.N4PGPSG,
            PermissionCodes.PracticaAcademica.N4PAF0PG,
            PermissionCodes.PracticaAcademica.N4PAF1PG,
            PermissionCodes.PracticaAcademica.N4PAF2PG
        };

        private bool IsCrossTeacherAccessDenied(int idTeacher)
        {
            if (User?.Identity?.IsAuthenticated != true)
                return true;

            var permissions = PermissionClaimHelper.ExtractPermissionCodes(User);
            if (TeacherReadAllPermissions.Any(permissions.Contains))
                return false;

            var currentUserId = User.GetUserId();
            return !currentUserId.HasValue || currentUserId.Value != idTeacher;
        }

        [RequirePermission(
            PermissionCodes.Configuraciones.N3CFSU,
            PermissionCodes.ProyectoGrado.N4PGPPR,
            PermissionCodes.ProyectoGrado.N4PGPPC,
            PermissionCodes.ProyectoGrado.N4PGPAR,
            PermissionCodes.ProyectoGrado.N4PGPPRR,
            PermissionCodes.ProyectoGrado.N4PGPSR,
            PermissionCodes.PracticaAcademica.N4PAF0PR,
            PermissionCodes.PracticaAcademica.N4PAF1PR,
            PermissionCodes.PracticaAcademica.N4PAF2PR)]
        [HttpGet("ByTeacher/{idTeacher}")]
        [ProducesResponseType(typeof(ApiResponse<List<TeacherCargoGroupDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAssignmentsByTeacher(
            int idTeacher,
            [FromQuery] int? idCargo = null,
            [FromQuery] bool includeRevoked = false)
        {
            if (IsCrossTeacherAccessDenied(idTeacher))
                return Forbid();

            if (idTeacher <= 0)
                return BadRequest(new ApiResponse<object> { Success = false, Errors = new List<string> { "El ID de docente debe ser válido." } });

            var query = new GetTeachingAssignmentsByTeacherQuery(idTeacher, idCargo, includeRevoked);
            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<List<TeacherCargoGroupDto>> { Success = true, Data = result });
        }

        /// <summary>
        /// Obtiene las asignaciones y proyectos de un docente filtrados por un cargo específico.
        /// </summary>
        /// <param name="idTeacher">ID del docente (User)</param>
        /// <param name="idCargo">ID del cargo docente (TypeTeachingAssignment)</param>
        /// <param name="includeRevoked">Indica si se deben incluir asignaciones revocadas (por defecto false)</param>
        [RequirePermission(
            PermissionCodes.Configuraciones.N3CFSU,
            PermissionCodes.ProyectoGrado.N4PGPPR,
            PermissionCodes.ProyectoGrado.N4PGPPC,
            PermissionCodes.ProyectoGrado.N4PGPAR,
            PermissionCodes.ProyectoGrado.N4PGPPRR,
            PermissionCodes.ProyectoGrado.N4PGPSR,
            PermissionCodes.PracticaAcademica.N4PAF0PR,
            PermissionCodes.PracticaAcademica.N4PAF1PR,
            PermissionCodes.PracticaAcademica.N4PAF2PR)]
        [HttpGet("ByTeacherAndCargo/{idTeacher}/{idCargo}")]
        [ProducesResponseType(typeof(ApiResponse<List<TeacherAssignedProjectDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAssignmentsByTeacherAndCargo(
            int idTeacher,
            int idCargo,
            [FromQuery] bool includeRevoked = false)
        {
            if (IsCrossTeacherAccessDenied(idTeacher))
                return Forbid();

            if (idTeacher <= 0 || idCargo <= 0)
                return BadRequest(new ApiResponse<object> { Success = false, Errors = new List<string> { "Los IDs de docente y cargo deben ser válidos." } });

            var query = new GetTeachingAssignmentsByTeacherAndCargoQuery(idTeacher, idCargo, includeRevoked);
            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<List<TeacherAssignedProjectDto>> { Success = true, Data = result });
        }
        
        [RequirePermission(
            PermissionCodes.ProyectoGrado.N4PGPPA,
            PermissionCodes.ProyectoGrado.N4PGPAA,
            PermissionCodes.PracticaAcademica.N4PAF0PA,
            PermissionCodes.ProyectoGrado.N3PGRP,
            PermissionCodes.Emprendimiento.N3EMSGA,
            PermissionCodes.Emprendimiento.N2EMR)]
        [HttpPost]
        public override async Task<IActionResult> Create([FromBody] TeachingAssignmentDto dto)
        {
            if (User?.Identity?.IsAuthenticated != true)
                return Forbid();

            var effectiveDto = dto;
            var permissions = PermissionClaimHelper.ExtractPermissionCodes(User);
            var canAssignOfficially =
                permissions.Contains(PermissionCodes.ProyectoGrado.N4PGPPA) ||
                permissions.Contains(PermissionCodes.ProyectoGrado.N4PGPAA) ||
                permissions.Contains(PermissionCodes.PracticaAcademica.N4PAF0PA) ||
                permissions.Contains(PermissionCodes.Emprendimiento.N3EMSGA);

            if (!canAssignOfficially)
                effectiveDto = dto with { IsConfirmed = false };

            var result = await _mediator.Send(new CreateTeachingAssignmentCommand(effectiveDto, User.GetCurrentUserInfo()));
            return CreatedAtAction(nameof(GetByIdInscription), new { id = result.IdInscriptionModality }, new ApiResponse<TeachingAssignmentDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ProyectoGrado.N4PGPPA, PermissionCodes.ProyectoGrado.N4PGPAA, PermissionCodes.PracticaAcademica.N4PAF0PA)]
        [HttpPut("{id}")]
        public override async Task<IActionResult> Update(int id, [FromBody] TeachingAssignmentDto dto)
        {
            var result = await _mediator.Send(new UpdateTeachingAssignmentCommand(id, dto, User.GetCurrentUserInfo()));
            return Ok(new ApiResponse<TeachingAssignmentDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ProyectoGrado.N4PGPPA, PermissionCodes.ProyectoGrado.N4PGPAA, PermissionCodes.PracticaAcademica.N4PAF0PA)]
        [HttpPatch("{id}/status")]
        public override async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusRequestDto dto)
        {
            var result = await _mediator.Send(new UpdateTeachingAssignmentStatusCommand(
                id,
                dto.StatusRegister,
                User.GetCurrentUserInfo(),
                dto.OperationRegister));

            return result
                ? Ok(new ApiResponse<object> { Success = true, Messages = new List<string> { "Entity status updated successfully" } })
                : NotFound(new ApiResponse<object> { Success = false, Errors = new List<string> { "Entity not found or update failed" } });
        }

        [NonAction]
        public override Task<IActionResult> GetById(int id)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> GetAll([FromQuery] PaginatedRequest request)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> CreateMultiple([FromBody] List<TeachingAssignmentDto> dtos)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }
    }
}