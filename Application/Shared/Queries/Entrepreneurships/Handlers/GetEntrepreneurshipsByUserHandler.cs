using Application.Shared.DTOs.Entrepreneurships;
using AutoMapper;
using Domain.Interfaces.Repositories;
using MediatR;

namespace Application.Shared.Queries.Entrepreneurships.Handlers
{
    public class GetEntrepreneurshipsByUserHandler : IRequestHandler<GetEntrepreneurshipsByUserQuery, List<EntrepreneurshipWithDetailsDto>>
    {
        private readonly IEntrepreneurshipRepository _repository;
        private readonly IMapper _mapper;

        public GetEntrepreneurshipsByUserHandler(IEntrepreneurshipRepository repository, IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<List<EntrepreneurshipWithDetailsDto>> Handle(GetEntrepreneurshipsByUserQuery request, CancellationToken cancellationToken)
        {
            var result = await _repository.GetByUserAsync(request.UserId, request.Status, cancellationToken);
            var ordered = result
                .OrderByDescending(x => x.Entrepreneurship.CreatedAt)
                .ThenByDescending(x => x.Entrepreneurship.Id)
                .ToList();
            return _mapper.Map<List<EntrepreneurshipWithDetailsDto>>(ordered);
        }
    }
}
