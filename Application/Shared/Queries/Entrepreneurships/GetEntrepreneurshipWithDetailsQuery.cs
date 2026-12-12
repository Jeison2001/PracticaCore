using Application.Shared.DTOs.Entrepreneurships;
using MediatR;

namespace Application.Shared.Queries.Entrepreneurships
{
    public record GetEntrepreneurshipWithDetailsQuery(int Id) : IRequest<EntrepreneurshipWithDetailsDto>;
}
