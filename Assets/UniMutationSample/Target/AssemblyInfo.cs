using System.Runtime.CompilerServices;

// With this, ExtendedTarget also sees the mutant switch of this assembly. Its csc.rsp makes the warning about two types of the
// same name an error, so a run on both fails to compile when their switches share a name.
[assembly: InternalsVisibleTo("UniMutation.Sample.ExtendedTarget")]
