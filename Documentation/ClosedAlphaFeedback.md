# Milestone 93 Closed Alpha Feedback

Press **F8** or choose **Feedback [F8]** from the development main menu, lobby, or Battlefield and Training Grounds pause menus. Select Bug, Balance Issue, UX Problem, Network Problem, Visual Problem, or Other. Add details if helpful, review the attached context, then choose **Save feedback**. Press **Esc** to close the form. Opening the form blocks local gameplay input while a multiplayer round continues.

The form snapshots the game version, active scene, match and connection states, your team, round-trip ping, in-game position, and equipped weapon when opened. Local host ping is 0 ms. Unavailable ping is stored as `-1`, and `hasPosition` indicates whether a local in-game position was available.

Recent diagnostics contain up to 24 safe summaries from the preceding two minutes. These include match and connection transitions, selected world and network warnings, and runtime error categories. You can review or omit them. Reports exclude raw messages, stack traces, room names, and account data. Keep passwords, account details, and personal information out of optional notes. The form rejects common credential and contact formats.

The Unity Editor and development builds write one versioned JSON file per submission to `Application.persistentDataPath/AlphaFeedback`. Copy the JSON files to share them with the development team. `IFeedbackSink` is the storage contract, with `LocalFeedbackSink` wired by the menu.
