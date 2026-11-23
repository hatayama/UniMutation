// UniMutation's own code, not derived from Stryker.NET.
// Empty stand-ins for option types that the ported files mention in signatures but UniMutation never uses.
// Their real definitions live in parts of Stryker.NET that were not ported (option parsing and project components).
namespace Stryker.Abstractions.Options
{
    public interface ILogOptions
    {
    }

    public interface IExclusionPattern
    {
    }
}

namespace Stryker.Abstractions.ProjectComponents
{
    public interface IFilePattern
    {
    }
}
