using Api.Authorization;
using Api.Responses;
using Application.Shared.Commands.TeacherEnabledCargos;
using Application.Shared.DTOs.TeacherEnabledCargos;
using Application.Shared.Queries.TeacherEnabledCargos;
using Domain.Common.Extensions;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Cargos habilitados por docente (TeacherEnabledCargo).
    /// GET /ByUser/{id}: cargos activos del docente.
    /// POST /ByUser/{id}: recibe el array de ids de cargos y reconcilia (upsert):
    /// activa los recibidos y desactiva los que ya no están en la lista.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class TeacherEnabledCargoController : ControllerBase
    {
        private readonly IMediator _mediator;

        public TeacherEnabledCargoController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Obtiene los cargos habilitados (activos) de un docente.
        /// </summary>
        /// <param name="id">ID del docente (User)</param>
        [RequirePermission(PermissionCodes.Configuraciones.N3CFSU, PermissionCodes.Configuraciones.N3CFSRL)]
        [HttpGet("ByUser/{id}")]
        public async Task<IActionResult> GetEnabledCargosByUser(int id)
        {
            if (id <= 0)
                return BadRequest(new ApiResponse<object> { Success = false, Errors = new List<string> { "El ID de usuario debe ser válido." } });

            var result = await _mediator.Send(new GetTeacherEnabledCargosQuery { UserId = id });
            return Ok(new ApiResponse<List<TeacherEnabledCargoDto>> { Success = true, Data = result });
        }

        /// <summary>
        /// Obtiene los docentes activos que tienen habilitado un cargo específico.
        /// </summary>
        /// <param name="idCargo">ID del tipo de asignación docente (TypeTeachingAssignment)</param>
        [RequirePermission(
            PermissionCodes.ProyectoGrado.N3PGRP,
            PermissionCodes.ProyectoGrado.N4PGPPA,
            PermissionCodes.ProyectoGrado.N4PGPAA,
            PermissionCodes.PracticaAcademica.N4PAF0PA,
            PermissionCodes.Emprendimiento.N3EMSGA,
            PermissionCodes.Emprendimiento.N2EMR,
            PermissionCodes.Configuraciones.N3CFSU)]
        [HttpGet("ByCargo/{idCargo}")]
        public async Task<IActionResult> GetTeachersByCargo(int idCargo)
        {
            if (idCargo <= 0)
                return BadRequest(new ApiResponse<object> { Success = false, Errors = new List<string> { "El ID de cargo debe ser válido." } });

            var result = await _mediator.Send(new GetTeachersByCargoQuery { CargoId = idCargo });
            return Ok(new ApiResponse<List<TeacherByCargoDto>> { Success = true, Data = result });
        }

        /// <summary>
        /// Asigna los cargos habilitados a un docente (lista completa: upsert semántico).
        /// </summary>
        /// <param name="request">UserId del docente y array de ids de TypeTeachingAssignment habilitados</param>
        [RequirePermission(PermissionCodes.Configuraciones.N3CFSU, PermissionCodes.Configuraciones.N3CFSRL)]
        [HttpPost("ByUser")]
        public async Task<IActionResult> AssignEnabledCargos([FromBody] AssignTeacherEnabledCargosRequestDto request)
        {
            if (request == null || request.UserId <= 0)
                return BadRequest(new ApiResponse<object> { Success = false, Errors = new List<string> { "El ID de usuario debe ser válido." } });

            var result = await _mediator.Send(new AssignTeacherEnabledCargosCommand
            {
                UserId = request.UserId,
                TypeTeachingAssignmentIds = request.TypeTeachingAssignmentIds ?? new List<int>(),
                CurrentUser = User.GetCurrentUserInfo()
            });

            return Ok(new ApiResponse<List<TeacherEnabledCargoDto>> { Success = true, Data = result });
        }
    }
}
