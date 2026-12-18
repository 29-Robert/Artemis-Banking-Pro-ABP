using FluentValidation;

namespace ArtemisBankingPro.Application.Validators
{
    /// <summary>
    /// Reglas reutilizadas por varios validadores, para que el mismo dato se valide igual en todo el sistema.
    /// </summary>
    public static class ValidationRules
    {
        public const int MaxPageSize = 100;

        /// <summary>Mínimo 6 caracteres, mayúscula, minúscula, número y carácter especial.</summary>
        public static IRuleBuilderOptions<T, string?> StrongPassword<T>(this IRuleBuilder<T, string?> rule)
        {
            return rule
                .MinimumLength(6).WithMessage("La contraseña debe tener al menos 6 caracteres.")
                .Matches(@"[A-Z]+").WithMessage("La contraseña debe contener al menos una letra mayúscula.")
                .Matches(@"[a-z]+").WithMessage("La contraseña debe contener al menos una letra minúscula.")
                .Matches(@"[0-9]+").WithMessage("La contraseña debe contener al menos un número.")
                .Matches(@"[\!\?\*\.]+").WithMessage("La contraseña debe contener al menos un carácter especial (!? *.).");
        }

        public static IRuleBuilderOptions<T, string?> AccountNumber<T>(this IRuleBuilder<T, string?> rule)
        {
            return rule
                .NotEmpty().WithMessage("El número de cuenta es requerido.")
                .Matches(@"^\d{9}$").WithMessage("El número de cuenta debe tener exactamente 9 dígitos.");
        }

        public static IRuleBuilderOptions<T, int> PageNumber<T>(this IRuleBuilder<T, int> rule)
        {
            return rule.GreaterThanOrEqualTo(1).WithMessage("La página debe ser mayor o igual a 1.");
        }

        public static IRuleBuilderOptions<T, int> PageSize<T>(this IRuleBuilder<T, int> rule)
        {
            return rule.InclusiveBetween(1, MaxPageSize).WithMessage($"El tamaño de página debe estar entre 1 y {MaxPageSize}.");
        }
    }
}
