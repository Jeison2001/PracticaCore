using Api.Authorization;
using Api.Responses;
using Application.Shared.Commands.InscriptionWithStudents;
using Application.Shared.DTOs;
using Application.Shared.DTOs.InscriptionWithStudents;
using Application.Shared.Queries.InscriptionWithStudents;
using Domain.Common;
using Domain.Common.Extensions;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Api.Controllers
{
    /// <summary>
    /// Controlador de Inscripciones de Modalidad. No hereda de GenericController porque
    /// usa queries específicas (InscriptionWithStudents) y el command CreateInscriptionWithStudents.
    /// GetAll/GetById retornan estudiantes junto con la inscripción.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class InscriptionController : ControllerBase
    {
        private readonly IMediator _mediator;

        public InscriptionController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [RequirePermission(
            PermissionCodes.ModalidadesGrado.N3MGPG,
            PermissionCodes.ModalidadesGrado.N3MGPR,
            PermissionCodes.ModalidadesGrado.N3MGPE,
            PermissionCodes.ModalidadesGrado.N3MGPI)]
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] PaginatedRequest request)
        {
            var query = new GetAllInscriptionWithStudentsQuery
            {
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                SortBy = request.SortBy,
                IsDescending = request.IsDescending,
                Filters = request.Filters,
                CursorId = request.CursorId,
                CursorCreatedAt = request.CursorCreatedAt,
                SkipTotalCount = request.SkipTotalCount
            };

            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<PaginatedResult<InscriptionWithStudentsResponseDto>> { Success = true, Data = result });
        }

        [RequirePermission(
            PermissionCodes.ModalidadesGrado.N2MGC,
            PermissionCodes.ModalidadesGrado.N3MGPG,
            PermissionCodes.ModalidadesGrado.N3MGPR,
            PermissionCodes.ModalidadesGrado.N3MGPE,
            PermissionCodes.ModalidadesGrado.N3MGPI)]
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            if (await this.IsInscriptionReadAccessDeniedAsync(
                    id,
                    allowUnconfirmedStudent: true,
                    ct,
                    PermissionCodes.ModalidadesGrado.N3MGPG,
                    PermissionCodes.ModalidadesGrado.N3MGPR,
                    PermissionCodes.ModalidadesGrado.N3MGPE,
                    PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                return Forbid();
            }

            var result = await _mediator.Send(new GetInscriptionWithStudentsQuery(id, User.GetCurrentUserInfo()), ct);
            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N2MGR, PermissionCodes.ModalidadesGrado.N2MGC, PermissionCodes.ProyectoGrado.N3PGRP)]
        [HttpGet("ByUser/{id}")]
        public async Task<IActionResult> GetByUserId(int id, bool? status = null)
        {
            if (this.IsCrossActorAccessDenied(
                    id,
                    PermissionCodes.ModalidadesGrado.N3MGPR,
                    PermissionCodes.ModalidadesGrado.N3MGPG,
                    PermissionCodes.ModalidadesGrado.N3MGPE,
                    PermissionCodes.ModalidadesGrado.N3MGPI))
            {
                return Forbid();
            }

            var query = new GetInscriptionWithStudentsByUserQuery(id, status);
            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<List<InscriptionWithStudentsResponseDto>> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N2MGR)]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] InscriptionWithStudentsCreateDto dto)
        {
            var currentUser = User.GetCurrentUserInfo();
            var result = await _mediator.Send(new CreateInscriptionWithStudentsCommand(dto, currentUser));
            return CreatedAtAction(nameof(GetById), new { id = result.InscriptionModality.Id },
                new ApiResponse<InscriptionWithStudentsDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N2MGC, PermissionCodes.ModalidadesGrado.N2MGR)]
        [HttpPost("{id}/confirm-participation")]
        public async Task<IActionResult> ConfirmParticipation(int id)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(
                new RespondInscriptionInvitationCommand(id, Accept: true, User.GetCurrentUserInfo()),
                ct);
            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N2MGC, PermissionCodes.ModalidadesGrado.N2MGR)]
        [HttpPost("{id}/reject-participation")]
        public async Task<IActionResult> RejectParticipation(int id)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(
                new RespondInscriptionInvitationCommand(id, Accept: false, User.GetCurrentUserInfo()),
                ct);
            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N2MGR, PermissionCodes.ModalidadesGrado.N2MGC)]
        [HttpPost("{id}/companions")]
        public async Task<IActionResult> AddCompanionsOnce(int id, [FromBody] AddInscriptionCompanionsDto dto)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(
                new AddInscriptionCompanionsOnceCommand(id, dto, User.GetCurrentUserInfo()),
                ct);
            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto>
            {
                Success = true,
                Data = result,
                Messages = new List<string> { "Compañero(s) agregado(s) exitosamente. Esta modificación única ya quedó registrada." }
            });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N3MGPE)]
        [HttpGet("{id}/deletion-eligibility")]
        public async Task<IActionResult> GetDeletionEligibility(int id)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(new GetInscriptionDeletionEligibilityQuery(id), ct);
            return Ok(new ApiResponse<InscriptionDeletionEligibilityDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N3MGPE)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(
            int id,
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DeleteInscriptionModalityDto? dto = null,
            [FromQuery] string? reason = null)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var effectiveReason = !string.IsNullOrWhiteSpace(dto?.Reason) ? dto.Reason : (reason ?? string.Empty);
            var result = await _mediator.Send(
                new DeleteInscriptionModalityCommand(id, effectiveReason, User.GetCurrentUserInfo()),
                ct);

            return Ok(new ApiResponse<DeleteInscriptionModalityResponseDto>
            {
                Success = true,
                Data = result,
                Messages = new List<string> { "Registro de selección de modalidad eliminado (borrado lógico) exitosamente." }
            });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N3MGPI)]
        [HttpPost("{id}/students")]
        public async Task<IActionResult> AddStudent(int id, [FromBody] AddStudentToInscriptionDto dto)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(
                new AddStudentToInscriptionCommand(id, dto, User.GetCurrentUserInfo()),
                ct);

            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto>
            {
                Success = true,
                Data = result,
                Messages = new List<string> { "Integrante agregado a la inscripción exitosamente." }
            });
        }

        [RequirePermission(PermissionCodes.ModalidadesGrado.N3MGPI)]
        [HttpDelete("{id}/students/{userId}")]
        public async Task<IActionResult> RemoveStudent(int id, int userId)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var result = await _mediator.Send(
                new RemoveStudentFromInscriptionCommand(id, userId, User.GetCurrentUserInfo()),
                ct);

            return Ok(new ApiResponse<InscriptionWithStudentsResponseDto>
            {
                Success = true,
                Data = result,
                Messages = new List<string> { "Integrante retirado de la inscripción exitosamente." }
            });
        }

    }
}