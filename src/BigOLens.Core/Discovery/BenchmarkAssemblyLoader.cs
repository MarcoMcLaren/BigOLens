using System.Reflection;
using System.Runtime.Loader;

namespace BigOLens.Core.Discovery;

/// <summary>
/// Loads a user benchmark assembly (plus its dependencies) from an arbitrary path.
/// </summary>
public static class BenchmarkAssemblyLoader
{
    public static Assembly Load(string assemblyPath)
    {
        var fullPath = Path.GetFullPath(assemblyPath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Assembly not found: {fullPath}", fullPath);
        }

        var context = new BenchmarkLoadContext(fullPath);
        return context.LoadFromAssemblyPath(fullPath);
    }

    /// <summary>
    /// Resolves dependencies via the assembly's .deps.json when present, falling back
    /// to same-directory probing. BigOLens.Testing is deliberately deferred to the
    /// default load context so attribute types unify with the ones this host references
    /// (otherwise reflection would see a different ComplexityBenchmarkAttribute type).
    /// </summary>
    private sealed class BenchmarkLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver? _resolver;
        private readonly string _directory;

        public BenchmarkLoadContext(string assemblyPath)
            : base(name: $"BigOLens:{Path.GetFileName(assemblyPath)}", isCollectible: false)
        {
            _directory = Path.GetDirectoryName(assemblyPath)!;
            try
            {
                _resolver = new AssemblyDependencyResolver(assemblyPath);
            }
            catch (InvalidOperationException)
            {
                _resolver = null; // no .deps.json next to the assembly
            }
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (string.Equals(assemblyName.Name, "BigOLens.Testing", StringComparison.OrdinalIgnoreCase))
            {
                return null; // unify with the host's copy
            }

            var path = _resolver?.ResolveAssemblyToPath(assemblyName);
            if (path is null && assemblyName.Name is { } simpleName)
            {
                var candidate = Path.Combine(_directory, simpleName + ".dll");
                if (File.Exists(candidate))
                {
                    path = candidate;
                }
            }

            return path is null ? null : LoadFromAssemblyPath(path);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var path = _resolver?.ResolveUnmanagedDllToPath(unmanagedDllName);
            return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
        }
    }
}
