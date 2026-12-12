using Application.Shared.DTOs.Entrepreneurships;
using AutoMapper;
using Domain.Interfaces.Repositories;
using MediatR;

namespace Application.Shared.Queries.Entrepreneurships.Handlers
{
    public class GetEntrepreneurshipWithDetailsQueryHandler : IRequestHandler<GetEntrepreneurshipWithDetailsQuery, EntrepreneurshipWithDetailsDto>
    {
        private readonly IEntrepreneurshipRepository _repository;
        private readonly IMapper _mapper;

        public GetEntrepreneurshipWithDetailsQueryHandler(IEntrepreneurshipRepository repository, IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<EntrepreneurshipWithDetailsDto> Handle(GetEntrepreneurshipWithDetailsQuery request, CancellationToken cancellationToken)
        {
            var entity = await _repository.GetWithDetailsAsync(request.Id);
            if (entity == null) throw new KeyNotFoundException($"Entrepreneurship with ID {request.Id} not found.");
            return _mapper.Map<EntrepreneurshipWithDetailsDto>(entity);
        }
    }
}
