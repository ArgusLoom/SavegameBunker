# Phase 8 deferred items

Found while executing a plan, outside its scope.

| Found in | Item |
|----------|------|
| 08-02 | `DetailView.xaml`: the Restore button of a backup row binds its `ToolTip` through `RelativeSource AncestorType=ui:FluentWindow`. When the selection moves away from a game with backups, the rows that leave the tree write "Cannot find source for binding" for `Detail.RestoreDisabledReason`. Nothing is visible to the player. A window test that asserts an empty binding trace across such a change fails on it. |
