using Application.Shared.Commands.InscriptionWithStudents;
using FluentValidation;

namespace Application.Validations.SpecificValidators.InscriptionWithStudents
{
    public class DeleteInscriptionModalityCommandValidator : AbstractValidator<DeleteInscriptionModalityCommand>
    {
        public DeleteInscriptionModalityCommandValidator()
        {
            RuleFor(x => x.InscriptionModalityId)
                .GreaterThan(0)
                .WithMessage("El identificador de la inscripción debe ser mayor a 0.");

            RuleFor(x => x.Reason)
                .NotEmpty()
                .WithMessage("El motivo de eliminación es obligatorio.")
                .Must(reason => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length >= 5)
                .WithMessage("Debe proporcionar un motivo de eliminación de al menos 5 caracteres.")
                .MaximumLength(500)
                .WithMessage("El motivo de eliminación no puede superar los 500 caracteres.");
        }
    }
}
