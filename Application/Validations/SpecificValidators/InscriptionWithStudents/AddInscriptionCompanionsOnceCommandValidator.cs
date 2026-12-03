using System.Text.RegularExpressions;
using Application.Shared.Commands.InscriptionWithStudents;
using FluentValidation;

namespace Application.Validations.SpecificValidators.InscriptionWithStudents
{
    public class AddInscriptionCompanionsOnceCommandValidator : AbstractValidator<AddInscriptionCompanionsOnceCommand>
    {
        private static readonly Regex IdentificationRegex = new(@"^[A-Za-z0-9\-]{4,20}$", RegexOptions.Compiled);

        public AddInscriptionCompanionsOnceCommandValidator()
        {
            RuleFor(x => x.InscriptionModalityId)
                .GreaterThan(0)
                .WithMessage("El identificador de la inscripción debe ser mayor que cero.");

            RuleFor(x => x.Dto)
                .NotNull()
                .WithMessage("Los datos de los compañeros a agregar son obligatorios.");

            When(x => x.Dto != null, () =>
            {
                RuleFor(x => x.Dto.Students)
                    .NotEmpty()
                    .WithMessage("Debes indicar al menos un compañero para agregar a la modalidad.");

                RuleForEach(x => x.Dto.Students).ChildRules(student =>
                {
                    student.RuleFor(s => s.IdIdentificationType)
                        .GreaterThan(0)
                        .WithMessage("El tipo de identificación del compañero es obligatorio.");

                    student.RuleFor(s => s.Identification)
                        .Must(id => !string.IsNullOrWhiteSpace(id))
                        .WithMessage("La identificación del compañero es obligatoria.")
                        .Must(id => string.IsNullOrWhiteSpace(id) || IdentificationRegex.IsMatch(id.Trim()))
                        .WithMessage("La identificación del compañero debe contener entre 4 y 20 caracteres válidos.");
                });
            });
        }
    }
}
