namespace localmarket_preordersystem.Application.Common.Exceptions
{
    public class ConcurrencyConflictException(string message) : Exception(message)
    {
    }
}