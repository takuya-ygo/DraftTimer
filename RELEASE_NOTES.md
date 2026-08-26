# DraftTimer Release Notes

## v1.1.0 (2026-08-27)

### 主な変更

- トップ画面からタイマー選択と開始操作をタイマー設定一覧画面へ移動
- タイマー設定一覧に選択中のタイマー名と「この設定で始める」ボタンを追加
- タイマー設定編集画面と既定値設定画面の共通部品・共通ロジックを整理
- タイマー画面と設定画面の時間目安を共通計算に統一
- タイマー名を一覧で見切れない長さに保存時制限
- タイマー一覧のドラッグ＆ドロップに挿入位置表示を追加し、並べ替え位置を修正
- 一時停止中はカウントダウン、待機時間、音声案内を停止し、再開時に継続するよう変更
- Reset直後のStart、60分表示、終了後のフェイズ移動などの状態遷移を修正
- デッキ構築フェイズ以降はパック数表示を非表示化
- 設定保存を一時ファイルとバックアップを使用する方式へ変更し、保存失敗時の表示を追加
- 設定ファイルの保存先をユーザーのローカルアプリデータフォルダーへ変更
- xUnitテストプロジェクトを追加（正常系54件）

### 配布形式

- 対象OS: Windows x64
- 対象フレームワーク: .NET 10
- 自己完結型・単一ファイルの `DraftTimer.exe`

## v1.0.1 (2025-12-19)

### 🎯 Major Features

#### User Interface Improvements
- **Phase Progression List**: Added a left-side panel displaying all phases with current phase highlighting and total estimated time display
- **Play/Pause Button**: Integrated Start and Stop buttons into a single Play/Pause button with dynamic text ("Start ▶" / "Stop ⏸")
- **Two-Column Layout**: Redesigned Timer Settings and Default Timer Settings screens with a two-column layout for better visibility
- **Navigation Buttons**: Updated button labels with emojis (⏪ Previous Phase, ⏩ Next Phase) and improved layout

#### Timer Management
- **Copy Timer Functionality**: Added a "Copy" button in Timer Settings List to duplicate existing timer configurations
- **Drag and Drop Reordering**: Implemented drag-and-drop functionality to reorder timer settings in the list
- **Auto-Selection**: Timer dropdown on the top screen now automatically selects the most recently used, created, or edited timer setting

#### Settings Enhancements
- **Default Timer Settings Screen**: Created a dedicated screen for managing default values for new timer creation, accessible from Global Settings
- **Pass Direction Preview**: Added preview display showing pass direction for up to 3 packs in both Timer Settings and Default Timer Settings screens
- **Step Count Type Preview**: Enhanced preview display showing calculation formula and first 3 picks with line breaks
- **Per Card Last Pick**: Last pick in "Per Card" count type now displays "N/A" instead of time input (saves as 0 seconds)

### 🔧 Improvements

#### Input Validation
- **LostFocus Validation**: Changed second input field validation from `TextChanged` to `LostFocus` event, allowing free input during editing and validation only when focus is lost
- **Input Field Standardization**: Unified all second input field widths and added positive integer validation with automatic reversion to default values

#### Timer Playback
- **Pass Direction Implementation**: Fixed pass direction settings (Fixed/Alternate) to correctly reflect during timer playback
- **Phase Navigation**: Improved phase navigation behavior - when stopped, UI moves to selected phase; when playing, timer resumes from selected phase announcement
- **Session Intro Padding**: Added 2-second padding time at the end of the "Session Intro" phase
- **Announcement State**: Navigation while stopped now correctly sets the timer to announcement state, ensuring playback starts from the announcement when resumed

#### File Management
- **Configuration File Paths**: Changed JSON file paths for timer settings and global settings to be saved in the same directory as the executable after publishing
- **Project Optimization**: Optimized project settings for smaller executable size (DebugType: none, DebugSymbols: false, PublishReadyToRun: true, Optimize: true)

### 🗑️ Removed Features
- **Announce Mode Option**: Removed "Announce Mode" option from both Timer Settings and Global Settings screens
- **Restart Pack Button**: Removed "このパック先頭へ" (Restart Pack) button from Timer View

### 🐛 Bug Fixes
- Fixed issue where copying a timer and saving would inadvertently change the original timer's name
- Fixed timer name duplication by automatically appending "(number)" to new timer names when duplicates exist
- Fixed layout issues preventing buttons from being cut off in various screens
- Removed functionality that disabled Start/Stop button at the end of all phases

### 📝 Technical Details
- **Target Framework**: .NET 10.0-windows
- **Runtime**: win-x64, Self-contained, Single-file
- **Publish Size**: ~134.48 MB (executable), ~56.4 MB (zip archive)
- **Configuration Files**: All JSON files (global_settings.json, timer_settings.json, appsettings.json) are saved in the executable directory

### 📋 Notes
- All settings screens now use consistent label naming
- Input fields for "Step" count type and "Pack Interval" are left-aligned within their panels
- Phase progression list scroll area dynamically fits the window's vertical height
- Timer settings can be reordered via drag-and-drop in the Timer Settings List view
