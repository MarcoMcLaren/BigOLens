using System.Reflection;
using BigOLens.Core.Benchmarking;
using Xunit;

namespace BigOLens.Core.Tests;

public class MethodInvokerFactoryTests
{
    private static MethodInfo Method(string name) =>
        typeof(InvokerFixture).GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance)!;

    [Fact]
    public void Invokes_static_method_with_arguments()
    {
        var invoker = MethodInvokerFactory.Create(Method(nameof(InvokerFixture.StaticAdd)), instance: null);

        Assert.Equal(7, invoker([3, 4]));
    }

    [Fact]
    public void Invokes_instance_method()
    {
        var invoker = MethodInvokerFactory.Create(Method(nameof(InvokerFixture.Increment)), new InvokerFixture());

        Assert.Equal(11, invoker([10]));
    }

    [Fact]
    public void Invokes_void_method_and_returns_null()
    {
        var fixture = new InvokerFixture();
        var invoker = MethodInvokerFactory.Create(Method(nameof(InvokerFixture.Record)), fixture);

        Assert.Null(invoker([99]));
        Assert.Equal(99, fixture.LastRecorded);
    }

    [Fact]
    public void Handles_reference_type_arguments()
    {
        var invoker = MethodInvokerFactory.Create(Method(nameof(InvokerFixture.CountList)), instance: null);

        Assert.Equal(3, invoker([new List<int> { 1, 2, 3 }]));
    }

    [Fact]
    public void Missing_instance_for_instance_method_throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => MethodInvokerFactory.Create(Method(nameof(InvokerFixture.Increment)), instance: null));
    }

    private sealed class InvokerFixture
    {
        public int LastRecorded;

        public static int StaticAdd(int a, int b) => a + b;

        public int Increment(int value) => value + 1;

        public void Record(int value) => LastRecorded = value;

        public static int CountList(List<int> items) => items.Count;
    }
}
