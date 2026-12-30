using System;

namespace CodeProtection
{
  

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class ProtectAttribute : Attribute { }

  

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method, Inherited = false)]
    public sealed class DoNotProtectAttribute : Attribute { }
}
