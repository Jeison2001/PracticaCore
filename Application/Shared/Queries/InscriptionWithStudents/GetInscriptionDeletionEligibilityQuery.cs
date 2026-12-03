using Application.Shared.DTOs.InscriptionWithStudents;
using MediatR;

namespace Application.Shared.Queries.InscriptionWithStudents
{
    public record GetInscriptionDeletionEligibilityQuery(int InscriptionModalityId)
        : IRequest<InscriptionDeletionEligibilityDto>;
}
