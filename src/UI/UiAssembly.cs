// WPF only scales correctly on monitors with different DPI when the program says it was built for a new enough .NET.
// The compiler inside Windows does not add this by itself.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
