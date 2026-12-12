using Application.Shared.DTOs;
using Application.Shared.DTOs.Entrepreneurships;
using AutoMapper;
using Domain.Common;
using Domain.Interfaces.Repositories;
using MediatR;

namespace Application.Shared.Queries.Entrepreneurships.Handlers
{
    public class GetEntrepreneurshipsByTeacherHandler : IRequestHandler<GetEntrepreneurshipsByTeacherQuery, PaginatedResult<EntrepreneurshipWithDetailsDto>>
    {
        private readonly IEntrepreneurshipRepository _repository;
        private readonly IMapper _mapper;

        public GetEntrepreneurshipsByTeacherHandler(IEntrepreneurshipRepository repository, IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<PaginatedResult<EntrepreneurshipWithDetailsDto>> Handle(GetEntrepreneurshipsByTeacherQuery request, CancellationToken cancellationToken)
        {
            var result = await _repository.GetByTeacherAsync(
                request.TeacherId,
                request.PageNumber,
                request.PageSize,
                request.SortBy,
                request.IsDescending,
                request.Filters ?? new Dictionary<string, string>(),
                cancellationToken,
                request.CursorId,
                request.CursorCreatedAt,
                request.SkipTotalCount
            );

            return new PaginatedResult<EntrepreneurshipWithDetailsDto>
            {
                Items = _mapper.Map<List<EntrepreneurshipWithDetailsDto>>(result.Items),
                TotalRecords = result.TotalRecords,
                PageNumber = result.PageNumber,
                PageSize = result.PageSize,
                HasMoreRows = result.HasMoreRows,
                CursorCreatedAt = result.CursorCreatedAt,
                CursorId = result.CursorId
            };
        }
    }
}
