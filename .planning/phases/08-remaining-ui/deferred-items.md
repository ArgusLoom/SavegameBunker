# Phase 8 deferred items

Found while executing a plan, outside its scope.

| Found in | Item |
|----------|------|
| 08-02 | `DetailView.xaml`: the Restore button of a backup row binds its `ToolTip` through `RelativeSource AncestorType=ui:FluentWindow`. When the selection moves away from a game with backups, the rows that leave the tree write "Cannot find source for binding" for `Detail.RestoreDisabledReason`. Nothing is visible to the player. A window test that asserts an empty binding trace across such a change fails on it. |
| 08-02 | `ReopenTests.The_menu_offers_the_last_list_by_name_and_choosing_it_loads_it_checks_its_games_and_updates_the_marker` failed once in three full App runs (line 99: `Engine.Recorded` still empty), then passed in five runs of its class and in the next full run. The test and the code it covers were not changed by 08-02. |
| 08-02 | The search box reads "Search 1 games" for a list with one game (seen on a render of the window). Not touched by 08-02. |
| 08-17 | Acceptance script, not a window defect: UIA-056 (and UIA-064, which builds on it) asks to end the process during the swap, which is hard to hit by hand. UIA-035 steps 5 and 6 give another way, read from the recovery table and not tried in a running app: end the process during extraction and rename the save folder before the next start. UIA-056 was not among the items of 08-17 and is unchanged. |
