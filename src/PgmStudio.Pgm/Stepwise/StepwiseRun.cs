using PgmStudio.Domain;

namespace PgmStudio.Pgm.Stepwise;

/// <summary>A stepwise ground made in the studio: its steps run in order over one volume.</summary>
public static class StepwiseRun
{
    extension(StepwiseGround)
    {
        /// <summary>Run <paramref name="steps"/> in order over an empty volume on <paramref name="board"/>, keeping the
        /// drawn part's blocks after each and its entry in the record, and stopping after the step named
        /// <paramref name="stopAfter"/> where one is named. Throws for two steps of one name and for a
        /// <paramref name="stopAfter"/> no step has.</summary>
        public static StepwiseGround Run(StepwiseBoard board, IReadOnlyList<GroundStep> steps, string? stopAfter = null)
        {
            if (steps.GroupBy(step => step.Name).FirstOrDefault(group => group.Count() > 1) is { } twice)
                throw new ArgumentException($"two steps are named '{twice.Key}'", nameof(steps));
            if (stopAfter is not null && steps.All(step => step.Name != stopAfter))
                throw new ArgumentException($"no step is named '{stopAfter}'", nameof(stopAfter));

            var volume = new GroundVolume(board);
            var entries = new List<StepEntry>();
            var shots = new List<StepBlocks>();
            foreach (var step in steps)
            {
                var record = new GroundRecord([.. entries]);
                var writer = new StepWriter(volume, record, step.Name);
                step.Lay(volume, record, writer);
                entries.Add(writer.Entry());
                shots.Add(new StepBlocks(step.Name, StepBlocks.Ground, volume.Snapshot()));
                if (step.Name == stopAfter) break;
            }
            return new StepwiseGround(board, [.. volume.Palette], shots, new GroundRecord(entries));
        }
    }
}
