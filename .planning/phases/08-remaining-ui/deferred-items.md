# Phase 8 deferred items

Found while executing a plan, outside its scope.

| Found in | Item |
|----------|------|
| 08-02 | `DetailView.xaml`: the Restore button of a backup row binds its `ToolTip` through `RelativeSource AncestorType=ui:FluentWindow`. When the selection moves away from a game with backups, the rows that leave the tree write "Cannot find source for binding" for `Detail.RestoreDisabledReason`. Nothing is visible to the player. A window test that asserts an empty binding trace across such a change fails on it. |
| 08-02 | `ReopenTests.The_menu_offers_the_last_list_by_name_and_choosing_it_loads_it_checks_its_games_and_updates_the_marker` failed once in three full App runs (line 99: `Engine.Recorded` still empty), then passed in five runs of its class and in the next full run. The test and the code it covers were not changed by 08-02. |
| 08-02 | The search box reads "Search 1 games" for a list with one game (seen on a render of the window). Not touched by 08-02. |
| 08-12 | `DetailView.xaml`, `DetailMoreButton`: `ToolTip="{Binding Name, StringFormat=...}"` shows only the game name. WPF applies `StringFormat` to string targets only, and `ToolTip` is an object. UI-SPEC section 12.8 asks for "More actions for ‹game›". Seen by a probe assert in a view test (the tooltip was the bare name); the automation name is correct. The delete button of 08-12 binds its tooltip to its automation name instead. |
