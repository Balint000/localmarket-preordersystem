namespace localmarket_preordersystem.Application.Common.Exceptions
{
    public class ValidationException(IReadOnlyDictionary<string, string[]> errors) : Exception("Egy vagy több mező érvénytelen.")
    {
        public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
    }
}