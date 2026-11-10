# Changelog
All notable changes to this project template will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).

## [17.3.2] - 2026-11-10

### Changed
- The scene template dialog is shown the first time the project is opened.

## [17.3.1] - 2026-10-23

### Changed
- UUM-158364: fixed product name and bundle identifiers (Standalone, Android, iOS)

## [17.3.0] - 2026-09-10

### Changed
- Upgraded project to Unity 6000.7
- Disabled static batching

## [17.2.5] - 2026-08-07

### Changed
- Disabled the GPU Resident Drawer.

## [17.2.3] - 2026-07-22

### Removed
- Removed the `com.unity.visualscripting` package from the template manifest.

## [17.2.2] - 2026-06-17

### Fixed
- Fixed the URP blank template defaulting to Direct3D11 instead of Direct3D12 on Windows. [UUM-144623]

## [17.2.1] - 2026-05-29

### Changed
- Fixed an issue where the missing DataStore library folder caused import issues when creating templates.

## [17.2.0] - 2026-04-29

### Added
- Added support for fast enter playmode [COPT-3752]

### Changed
- Upgraded version to 6000.6.0a5

## [17.1.0] - 2025-12-23

### Changed

- Upgraded project to 6.0.62f1 LTS
- Set GPU Resident Drawer to Enabled on the RP Assets
- Set the scene to the scene template outdoors. 

## [17.0.15] - 2025-04-22
- Updated ReadmeEditor to use UITK with more readable link colors

## [17.0.14] - 2025-01-27
- Upgrade input system version to 1.12.0 so that a warning message is shown on platforms which require additional platform specific input system packages to be installed.

## [17.0.13] - 2024-12-19
- Upgrade input system version to 1.11.2
- Set InputHandler to input system exclusive

## [17.0.12] - 2024-10-09
- Upgrade serializedVersion

## [17.0.11] - 2024-07-24
- Refresh Library and Update Manifest for Unity 6

## [17.0.10] - 2024-04-04
- Restore Default Input Handler to "Both"
- Create and assign default input actions
- Update Editor Settings to prepare for trunk merge

## [17.0.9] - 2024-03-26
- Enable Incremental GC in ProjectSettings
- Enable Physics Reuse Collision Callbacks in ProjectSettings
- Upgrade Input System package

## [17.0.7] - 2024-03-23
- Enabled depth copy after opaques on PC and disabled depth priming on PC
- Set depth copy to after opaques (depth texture is still disabled) on mobile as well as disabled opaque copy on mobile.

## [17.0.6] - 2024-03-11
- Add a default render pipeline asset in Graphics Settings 

## [17.0.5] - 2024-02-14
- Use stable version of Input System package

## [17.0.4] - 2024-01-30
- Use Input System as default input handler

## [17.0.3] - 2024-01-22
- Fixed missing and adjust QualitySettings levels for platforms

## [17.0.2] - 2024-01-08
- Updated project to 2023.3
- Enabled Render Graph
- Added PC and Mobile QualitySettings levels

## [3.0.0] - 2022-10-20
- Updated project to 2022.2 (necesarry because of material upgrades)

## [2.0.3] - 2022-03-23
- Added PS5 to QualitySettings.asset.
- Added GameCore platforms to QualitySettings.asset.

## [2.0.2] - 2022-02-03
- Added IDE packages and Visual Scripting

## [2.0.1] - 2021-10-08
- Added Version Control, Test Framework, TextMeshPro, Timeline and Unity UI packages

## [2.0.0] - 2021-07-21
- First version of URP blank for 2021.2

### This is the first release of *Unity Package com.unity.template.urp-blank*
