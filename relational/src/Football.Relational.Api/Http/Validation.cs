using FluentValidation;
using Football.Relational.Domain;

namespace Football.Relational.Api.Http;

/// <summary>Dane wejściowe, które przed walidacją trzeba znormalizować (np. obciąć białe znaki).</summary>
public interface INormalizable<out T>
{
    T Normalize();
}

/// <summary>Normalizuje i waliduje treść żądania. Błędy trafiają do klienta jako 400 z polami.</summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        for (var i = 0; i < context.Arguments.Count; i++)
        {
            if (context.Arguments[i] is not T input) continue;
            if (input is INormalizable<T> normalizable)
            {
                input = normalizable.Normalize();
                context.Arguments[i] = input;
            }

            var result = await validator.ValidateAsync(input, context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                throw ApiException.Validation(result.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));
            }
        }
        return await next(context);
    }
}

/// <summary>Wspólne reguły walidacji z komunikatami po polsku.</summary>
public static class Rules
{
    public const string Required = "Pole jest wymagane.";

    public static IRuleBuilderOptions<T, string?> Name<T>(this IRuleBuilder<T, string?> rule, int maxLength, string label = "Nazwa") =>
        rule.NotNull().WithMessage(Required)
            .NotEmpty().WithMessage($"{label} jest wymagana.")
            .MaximumLength(maxLength).WithMessage($"{label} może mieć najwyżej {maxLength} znaków.");

    public static IRuleBuilderOptions<T, string?> PersonName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotNull().WithMessage(Required)
            .NotEmpty().WithMessage("Pole nie może być puste.")
            .MaximumLength(80).WithMessage("Pole może mieć najwyżej 80 znaków.");

    public static IRuleBuilderOptions<T, string?> Id<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotNull().WithMessage(Required)
            .Must(Ids.IsValid).WithMessage("Nieprawidłowy identyfikator.");

    public static IRuleBuilderOptions<T, string?> OptionalId<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => v is null || Ids.IsValid(v)).WithMessage("Nieprawidłowy identyfikator.");

    public static IRuleBuilderOptions<T, TValue?> Present<T, TValue>(this IRuleBuilder<T, TValue?> rule) where TValue : struct =>
        rule.NotNull().WithMessage(Required);

    public static IRuleBuilderOptions<T, string?> Code<T>(this IRuleBuilder<T, string?> rule, IReadOnlyDictionary<string, string> allowed) =>
        rule.NotNull().WithMessage(Required)
            .Must(v => v is not null && allowed.ContainsKey(v))
            .WithMessage($"Dozwolone wartości: {string.Join(", ", allowed.Keys)}.");

    public static IRuleBuilderOptions<T, DateOnly?> NotInFuture<T>(this IRuleBuilder<T, DateOnly?> rule) =>
        rule.NotNull().WithMessage(Required)
            .Must(d => d is null || d <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("Data nie może być z przyszłości.");

    public static IRuleBuilderOptions<T, string?> Money<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => v is null || Domain.Money.TryParse(v, out _))
            .WithMessage("Kwota musi mieć postać np. \"120000.00\": do 10 cyfr przed kropką i dokładnie 2 po niej.");

    public static IRuleBuilderOptions<T, string?> Currency<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => v is null || Currencies.All.ContainsKey(v))
            .WithMessage($"Dozwolone waluty: {string.Join(", ", Currencies.All.Keys)}.");

    /// <summary>Kwota i waluta są albo obie null, albo obie podane.</summary>
    public static void AmountWithCurrency<T>(this AbstractValidator<T> validator,
        Func<T, string?> amount, Func<T, string?> currency, string amountField)
    {
        validator.RuleFor(x => x).Custom((x, ctx) =>
        {
            if ((amount(x) is null) != (currency(x) is null))
                ctx.AddFailure("currency", $"Pola {amountField} i currency muszą być obydwa podane albo obydwa puste.");
        });
    }

    /// <summary>Koniec okresu nie może być wcześniejszy niż początek (null = brak końca).</summary>
    public static void Period<T>(this AbstractValidator<T> validator, Func<T, DateOnly?> start, Func<T, DateOnly?> end)
    {
        validator.RuleFor(x => x).Custom((x, ctx) =>
        {
            if (start(x) is { } s && end(x) is { } e && e < s)
                ctx.AddFailure("endDate", "Data końca nie może być wcześniejsza niż data początku.");
        });
    }
}
