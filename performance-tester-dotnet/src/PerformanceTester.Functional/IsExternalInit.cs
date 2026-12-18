#if NETSTANDARD2_0
// Polyfill to enable records and init-only properties in netstandard2.0.
// The compiler looks for it in this namespace, whatever the folder (IDE0130).
#pragma warning disable IDE0130
namespace System.Runtime.CompilerServices;
#pragma warning restore IDE0130

internal static class IsExternalInit;
#endif
