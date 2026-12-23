using System.Security.Cryptography;
using System.Text;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Install;

public sealed record PlannedStep(int Number, StepAction Action, string Partition, VerifiedImage? Image, string Description)
{
    public string Command => Action == StepAction.Erase ? $"fastboot erase {Partition}" : $"fastboot flash {Partition} {Image!.Name}";
}

/// <summary>What exactly will be done, built from the scenario and the verified archive. The archive itself cannot add steps.</summary>
public sealed class InstallPlan
{
    private InstallPlan(DistroProfile profile, VerificationReport archive, IReadOnlyList<PlannedStep> steps)
    {
        Profile = profile;
        Archive = archive;
        Steps = steps;
        var text = string.Join('\n', steps.Select(s => $"{s.Command} {s.Image?.Sha256}").Prepend(profile.Id));
        Fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    public DistroProfile Profile { get; }
    public VerificationReport Archive { get; }
    public IReadOnlyList<PlannedStep> Steps { get; }

    /// <summary>Identifies the plan the user has agreed to.</summary>
    public string Fingerprint { get; }

    public bool ErasesUserData => Steps.Any(s => s.Partition == "userdata");

    public static InstallPlan Create(DistroProfile profile, VerificationReport archive)
    {
        if (!profile.Scenario.IsVerified)
            throw new InstallerException(profile.Scenario.LockReason?.ToString() ?? Loc.T("Сценарий установки не подтверждён.", "The installation scenario is not confirmed."));
        if (!archive.IsValid)
            throw new InstallerException(Loc.T("Архив не прошёл проверку.", "The archive failed verification."));
        if (archive.ProfileId != profile.Id)
            throw new InstallerException(Loc.T("Архив проверен для другого дистрибутива.", "The archive was verified for another distribution."));

        var steps = profile.Scenario.Steps.Select((step, index) =>
        {
            if (!PartitionPolicy.IsAllowed(step.Action, step.Partition))
                throw new InstallerException(Loc.T($"Раздел {step.Partition} изменять запрещено.", $"Partition {step.Partition} must not be modified."));
            var image = step.Action == StepAction.Erase ? null : archive.Images.First(i => i.Name == step.Image);
            return new PlannedStep(index + 1, step.Action, step.Partition, image, step.Description.ToString());
        }).ToArray();
        return new InstallPlan(profile, archive, steps);
    }
}

/// <summary>Created only when the user presses the confirmation button. Valid for one phone and one plan.</summary>
public sealed record InstallConfirmation(string Serial, string PlanFingerprint);
