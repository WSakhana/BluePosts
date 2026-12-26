# BluePosts.Automation

A .NET 10 console application that collects Blizzard blue posts and releases the addon.

## How it works

```text
Windows scheduled task, every 15 minutes             GitHub Actions
----------------------------------------             --------------
RSS feed: which posts are new or updated?
forums / news.blizzard.com: read them
convert images, commit, push  ------------------->   "source" branch
start the workflow  ----------------------------->   rebuild BluePosts_Data.lua and Media/Posts
                                                     update changelogs, commit, tag, push to main
                                                              |
                                                              v
                                                     CurseForge webhook packages the tag
```

- The `source` branch holds the collected posts: `posts/<folder>/` with `index.html`, `metadata.json`, and converted images, plus `state.json`, which records the feed items already handled. It is written by the collector only.
- The tracker feed is only used to discover posts. Content comes from Blizzard's own pages.
- A post is collected again when the feed republishes it with a new date. It is only rewritten when its title, text, or image count changed.
- When a news article is renamed without a new date, the existing post is updated. Daily hotfix lists reuse one article with a new date, and stay separate posts.

## Install the collector

Requirements: .NET 10 SDK, Git, and GitHub CLI signed in with the account that owns the repository (`gh auth login`).

```powershell
.\.Tools\BluePosts.Automation\Install-CollectorTask.ps1
```

This publishes the collector to `D:\Automation\BluePosts` and registers the `BluePosts - Collector` task. Run it again after changing the code or to change an option:

| Option | Default | Meaning |
|---|---|---|
| `-RetentionDays` | `30` | Remove posts collected more than this many days ago. `0` keeps everything. |
| `-IntervalMinutes` | `15` | Time between runs. |
| `-InstallPath` | `D:\Automation\BluePosts` | Where the program, the `source` clone, and the logs live. |
| `-Disabled` | off | Register the task without letting it run. |

The task runs while the user is signed in, because the GitHub token stays in the Windows credential store. After time offline it catches up from the feed, which lists the latest 40 posts.

## When something fails

| Where | What happens |
|---|---|
| One post cannot be read | It is left out of `state.json` and tried again on the next run. Exit code `3`. |
| Push or workflow start fails | `.git/release-pending` stays in the `source` clone, and the next run finishes the job. Exit code `1`. |
| The GitHub workflow fails | The daily scheduled run, or the next new post, releases what is missing. |

Logs are in `D:\Automation\BluePosts\logs`, one file per day, kept for 30 days. Exit codes show up as "Last Run Result" in Task Scheduler.

## Release behavior

- A data refresh creates a tag such as `1.3.3`. Versions follow the latest tag: `1.0.9 -> 1.1.0`. There is no `v` prefix.
- If addon `.lua` files other than `BluePosts_Data.lua` also changed, which requires `--allow-dirty`, the tag gets a `-beta` suffix.
- If nothing releasable changed, no commit, tag, or push is created.
- To check a release without publishing it, run the workflow from the Actions tab with `dry_run` enabled.

## Commands

```powershell
$project = '.Tools\BluePosts.Automation'

# All options
dotnet run --project $project -- help

# Collect into a folder without publishing anything
dotnet run --project $project -- collect --store-path D:\Temp\blueposts

# Rebuild the addon data from that folder
dotnet run --project $project -- build-data --source-path D:\Temp\blueposts\posts
```

## Images

ImageSharp stays on 3.1 because newer versions need a paid license. The open advisories concern TIFF, ICC profiles, and histogram equalization. `ImageConverter` only enables the PNG, JPEG, GIF, WebP, and BMP decoders and skips metadata, so that code is never reached.
