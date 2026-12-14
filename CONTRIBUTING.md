# Contributing

Thanks for helping. Issues, ideas and pull requests are welcome.

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet build
dotnet test
pwsh samples/run-demo.ps1   # end-to-end run on a generated 16-photo library (Windows PowerShell works too)
```

CI runs the tests on Windows and Linux for every pull request.

## How changes reach `main`

`main` is protected: nobody pushes to it directly, the maintainer included. Every change arrives through a pull
request, and a pull request can only be merged after the maintainer has approved its latest commit and every review
conversation is resolved. Fork the repository, push to a branch in your fork, and open a pull request against `main`.

## How changes are judged

Most decisions in SnapStack are heuristics: what counts as a duplicate, blurry, a screenshot or a highlight. A change
to one of them should come with evidence from real photos, the way the existing defaults were set:

1. Run the pipeline on a real library before and after the change.
2. Look at a random sample of the photos whose outcome changed (ten or so per outcome is enough), at full size for
   anything about sharpness.
3. Describe what you saw in the pull request: how many changed, and how many of the sampled ones got better or worse.

**Never attach your own photos, file names or databases to an issue or pull request.** Describe what you saw
instead, or reproduce it with the demo library or freely licensed images.

## Code conventions

[`CLAUDE.md`](CLAUDE.md) lists the conventions: SOLID, small classes, `CancellationToken` on async methods, tests
named `Method_Scenario_ExpectedResult`, no dead or commented-out code, comments that explain *why*. The same file
guides AI coding assistants, so AI-assisted contributions follow the same rules. They are welcome; please say so in
the pull request.

[`docs/plan.md`](docs/plan.md) describes the design of each pipeline step and its known gaps; update it when you
change how a step decides.

## Database schema

The SQLite schema is created with `EnsureCreated` and there are no migrations yet. If you change `PhotoRecord`,
mention in the pull request that existing databases have to be deleted.

## License

By contributing you agree that your contribution is licensed under the [MIT License](LICENSE).
