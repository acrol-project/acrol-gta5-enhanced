# Code signing policy

**Status: releases are not signed yet.** We plan to apply to the [SignPath Foundation](https://signpath.org), which signs open-source software for free. This page describes how signing will work, and will be updated when it starts. Until then, Windows may warn that the publisher is unknown; the [install guide](install.md#1-start-acrol) explains what to do.

## What gets signed

Only programs built from the source code of [acrol-app](https://github.com/acrol-project/acrol-app), [acrol-core](https://github.com/acrol-project/acrol-core) and [acrol-gta5-enhanced](https://github.com/acrol-project/acrol-gta5-enhanced), by GitHub's own servers. The steps, and the exact version of each part, are public in [release.yml](https://github.com/acrol-project/acrol-app/blob/main/.github/workflows/release.yml). Parts made by others, such as the .NET runtime, are included as their makers published them and are not signed by us.

## Who does what

| Role | Who |
|---|---|
| Authors: may change the source code | [ArkanSky](https://github.com/Harkansky) |
| Reviewers: check every change proposed by someone else | [ArkanSky](https://github.com/Harkansky) |
| Approvers: approve each release by hand before it is signed | [ArkanSky](https://github.com/Harkansky) |

Everyone with one of these roles must use multi-factor authentication on GitHub and on SignPath.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

ACROL has no network features at all: no accounts, no statistics and no update check. Buttons that lead to a web page open it in your browser. If ACROL crashes, Windows may send a crash report to Microsoft, as it does for any program, depending on your Windows settings.

ACROL starts two programs that you install yourself, [OpenRAGE](https://github.com/Two-Play/openrage) and [ffmpeg](https://ffmpeg.org/), to work with files on your computer. Their makers are responsible for what those programs do.

## Changes to your computer

ACROL writes to the `mods` folder of each game you use it with, after asking. It never changes the game's original files. If Windows protects that folder, ACROL asks Windows once for each game to let your account change it. That permission covers `mods` only, also counts for other programs you run, and goes away when you delete the folder. Your stations are in `Documents\ACROL`, and the app's settings in `%APPDATA%\ACROL`. **Take out** on the app's Settings page, or `acrol gta5 uninstall`, takes its stations and other changes to the game's files out again. To remove ACROL itself, delete its folder, and its entry in your PATH if you made one.

## Reporting a problem

If you find a signed ACROL file that misbehaves or that did not come from our [releases](https://github.com/acrol-project/acrol-app/releases), please [open an issue](https://github.com/acrol-project/acrol-gta5-enhanced/issues).
