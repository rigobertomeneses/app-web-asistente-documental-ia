namespace Asistente.Api.Ai;

/// <summary>The model call failed after the SDK retries (network, timeout, 5xx). The stream ends with <c>model_unavailable</c>.</summary>
public sealed class ModelUnavailableException : Exception
{
    public ModelUnavailableException()
    {
    }

    public ModelUnavailableException(string message) : base(message)
    {
    }

    public ModelUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
