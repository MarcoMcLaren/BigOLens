using System.Linq.Expressions;
using System.Reflection;

namespace BigOLens.Core.Benchmarking;

/// <summary>
/// Compiles a MethodInfo into a <c>Func&lt;object?[], object?&gt;</c> via expression
/// trees. Compared to <see cref="MethodBase.Invoke(object, object[])"/> this keeps
/// per-call overhead tiny and constant, so it cannot distort the measured growth
/// curve of fast methods at small n.
/// </summary>
public static class MethodInvokerFactory
{
    public static Func<object?[], object?> Create(MethodInfo method, object? instance)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!method.IsStatic && instance is null)
        {
            throw new ArgumentNullException(nameof(instance), $"Instance required for non-static method {method.Name}.");
        }

        var argsParameter = Expression.Parameter(typeof(object?[]), "args");

        var arguments = method.GetParameters()
            .Select((p, i) => (Expression)Expression.Convert(
                Expression.ArrayIndex(argsParameter, Expression.Constant(i)),
                p.ParameterType))
            .ToArray();

        var call = Expression.Call(
            method.IsStatic ? null : Expression.Constant(instance),
            method,
            arguments);

        Expression body = method.ReturnType == typeof(void)
            ? Expression.Block(call, Expression.Constant(null, typeof(object)))
            : Expression.Convert(call, typeof(object));

        return Expression.Lambda<Func<object?[], object?>>(body, argsParameter).Compile();
    }
}
