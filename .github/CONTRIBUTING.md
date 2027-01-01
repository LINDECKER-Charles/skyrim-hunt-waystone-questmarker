# Contributing

Issues and pull requests are welcome: bug reports, compatibility reports, translations and ideas. Report a bug with the
[issue template](https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker/issues/new/choose). How the mod works
is described in [`docs/TECHNICAL.md`](../docs/TECHNICAL.md).

**No game file and no Hunt For The Way Stones file in the repository, ever**: do not commit, attach or paste their plugins,
scripts or assets. They belong to their authors.

## Prerequisites

- Windows and the .NET SDK of `global.json`. The unit tests need nothing else.
- To run `build`, `verify`, `package` or `deploy`: Skyrim Special Edition and a Mod Organizer 2 instance with
  Hunt For The Way Stones installed.
- To compile the scripts: the Creation Kit's compiler (`<game>\Papyrus Compiler\PapyrusCompiler.exe`), the vanilla
  sources (`Data\Scripts.zip`, or extracted to `Data\Source\Scripts`) and the SKSE sources under
  `Data\Scripts\Source`. The SkyUI headers are downloaded at a pinned commit.

## Tests

```
dotnet build WayStonesQuestMarkers.slnx   # warnings are errors
dotnet test --solution WayStonesQuestMarkers.slnx
python -m unittest discover --start-directory release/tests --top-level-directory .
python -m release.nexus check --version <version>
```

## Commands

```
dotnet run --project src/WayStonesQuestMarkers -- <command> [options]
```

| Command | Effect |
|---|---|
| `build` | Generate the mod, verify it, then publish it to `dist/` with `docs/verification.md`. |
| `verify` | Re-verify `dist/` against the installed files. Writes nothing. |
| `package` | Re-verify `dist/`, then write the archive to `work/release/`. |
| `package --from-dist` | CI path, without the game: archive `dist/`, checked against `docs/verification.md`, to `artifacts/`. |
| `deploy` | Copy the verified `dist/` into its MO2 mod folder. Never enables it. |
| `version` | Print `ModInfo.Version` alone. |

- `--mo2-ini <ModOrganizer.ini>`: instance to read instead of the detected global one.
- `--way-stones <HuntForTheWayStones.esp>`: plugin to read instead of those MO2 provides.
- `--recompile` (`build`): compile the scripts even when `dist/` holds scripts built from the current sources.

## Saves depend on these

- The order of [`data/waystones.csv`](../data/waystones.csv) is frozen: it is the order of every array of the tracker script.
- The FormIDs of the plugin are frozen: a save stores script state and quest progress by FormID.

## Adding a translation

1. Copy `data/texts/english.json` to `data/texts/<language>.json` and translate the values. Keep the keys and the
   `{place}`, `%.0f` and `{}` slots.
2. In `src/WayStonesQuestMarkers/Texts/GameLanguage.cs`, add a constant named after the file and use it for the language's
   entry in `All`.
3. Run `build`, then commit `data/`, the source change, `dist/` and `docs/verification.md`.

## Commits and releases

[Conventional Commits](https://www.conventionalcommits.org/), `type(scope): description`, in French, one coherent
change per commit. Scopes: `donnees`, `generateur`, `papyrus`, `textes`, `visuels`, `nexus`. English is accepted from
outside contributors. Branches: `type/short-kebab-description`, from `main`.

The version has a single source, `ModInfo.Version`. To release: run `build`, commit `dist/` with
`docs/verification.md`, date the `## [X.Y.Z] - YYYY-MM-DD` section of [`CHANGELOG.md`](CHANGELOG.md) (`Unreleased`
publishes nothing) and merge to `main`. CI creates the GitHub release; the repository variable `NEXUS_PUBLISH=true`
also sends it to Nexus Mods (see [`docs/nexus/`](../docs/nexus/README.md)).
