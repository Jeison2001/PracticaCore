using Application.Shared.DTOs.Entrepreneurships;
using MediatR;

namespace Application.Shared.Queries.Entrepreneurships
{
    public record GetEntrepreneurshipsByUserQuery : IRequest<List<EntrepreneurshipWithDetailsDto>>
    {
        public int UserId { get; set; }
        public bool? Status { get; set; }

        public GetEntrepreneurshipsByUserQuery(int userId, bool? status = null)
        {
            UserId = userId;
            Status = status;
        }
    }
}
