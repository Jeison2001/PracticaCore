using Api.Authorization;
using Api.Responses;
using Application.Shared.Commands.Entrepreneurships;
using Application.Shared.DTOs;
using Application.Shared.DTOs.Entrepreneurships;
using Application.Shared.Queries.Entrepreneurships;
using Domain.Entities;
using Domain.Common;
using Domain.Common.Extensions;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    public class EntrepreneurshipController : GenericController<Entrepreneurship, int, EntrepreneurshipDto>
    {
        private readonly IMediator _mediator;

        public EntrepreneurshipController(IMediator mediator) : base(mediator)
        {
            _mediator = mediator;
        }

        [RequirePermission(PermissionCodes.Emprendimiento.N2EMR, PermissionCodes.Emprendimiento.N3EMSGR)]
        [HttpPatch("{id}")]
        public async Task<IActionResult> Patch(int id, [FromBody] EntrepreneurshipPatchDto dto)
        {
            var currentUser = User.GetCurrentUserInfo();
            var command = new PatchEntrepreneurshipCommand(id, dto, currentUser);
            var result = await _mediator.Send(command);
            return Ok(new ApiResponse<EntrepreneurshipDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.Emprendimiento.N3EMSGG, PermissionCodes.Emprendimiento.N3EMSGR)]
        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAllWithDetails([FromQuery] PaginatedRequest request)
        {
            var query = new GetAllEntrepreneurshipsQuery
            {
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                SortBy = request.SortBy ?? string.Empty,
                IsDescending = request.IsDescending,
                Filters = request.Filters ?? new Dictionary<string, string>(),
                CursorId = request.CursorId,
                CursorCreatedAt = request.CursorCreatedAt,
                SkipTotalCount = request.SkipTotalCount
            };

            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<PaginatedResult<EntrepreneurshipWithDetailsDto>> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.Emprendimiento.N3EMSGG, PermissionCodes.Emprendimiento.N3EMSGR)]
        [HttpGet("WithDetails/{id}")]
        public async Task<IActionResult> GetWithDetails(int id)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            if (await this.IsInscriptionReadAccessDeniedAsync(
                    id,
                    ct,
                    ModalityPermissionCatalog.EntrepreneurshipManagementAndReview))
            {
                return Forbid();
            }

            var result = await _mediator.Send(new GetEntrepreneurshipWithDetailsQuery(id));
            return Ok(new ApiResponse<EntrepreneurshipWithDetailsDto> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.Emprendimiento.N2EMR, PermissionCodes.Emprendimiento.N2EMC)]
        [HttpGet("ByUser/{id}")]
        public async Task<IActionResult> GetByUserId(int id, bool? status = null)
        {
            if (this.IsCrossActorAccessDenied(
                    id,
                    ModalityPermissionCatalog.EntrepreneurshipManagementAndReview))
            {
                return Forbid();
            }

            var query = new GetEntrepreneurshipsByUserQuery(id, status);
            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<List<EntrepreneurshipWithDetailsDto>> { Success = true, Data = result });
        }

        [RequirePermission(PermissionCodes.Emprendimiento.N3EMSGR, PermissionCodes.Emprendimiento.N3EMSGC)]
        [HttpGet("ByTeacher/{id}")]
        public async Task<IActionResult> GetByTeacherId(int id, [FromQuery] PaginatedRequest request)
        {
            if (this.IsCrossActorAccessDenied(
                    id,
                    PermissionCodes.Emprendimiento.N3EMSGG))
            {
                return Forbid();
            }

            var query = new GetEntrepreneurshipsByTeacherQuery(
                id,
                request.PageNumber,
                request.PageSize,
                request.SortBy ?? string.Empty,
                request.IsDescending,
                request.Filters ?? new Dictionary<string, string>(),
                request.CursorId,
                request.CursorCreatedAt,
                request.SkipTotalCount
            );

            var result = await _mediator.Send(query);
            return Ok(new ApiResponse<PaginatedResult<EntrepreneurshipWithDetailsDto>> { Success = true, Data = result });
        }

        [NonAction]
        public override Task<IActionResult> GetAll([FromQuery] PaginatedRequest request)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> GetById(int id)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> Create([FromBody] EntrepreneurshipDto dto)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> CreateMultiple([FromBody] List<EntrepreneurshipDto> dtos)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> Update(int id, [FromBody] EntrepreneurshipDto dto)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }

        [NonAction]
        public override Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusRequestDto dto)
        {
            return Task.FromResult<IActionResult>(NotFound());
        }
    }
}