namespace Strictly.CQRS;

/// <summary>
/// Put by the Strictly.CQRS source generator on each generated <c>Send</c> overload: names the handler of the request,
/// so Go to Definition (or Ctrl+Click) on the handler type in the generated file leads to the handler.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class HandledByAttribute : Attribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="handlerType">The handler of the request.</param>
    public HandledByAttribute(Type handlerType)
    {
        HandlerType = handlerType;
    }

    /// <summary>The handler of the request.</summary>
    public Type HandlerType { get; }
}
