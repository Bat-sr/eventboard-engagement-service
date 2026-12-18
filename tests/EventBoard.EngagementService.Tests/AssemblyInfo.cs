using Xunit;

// The tests set process-wide environment variables (database name, key paths), so they must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
