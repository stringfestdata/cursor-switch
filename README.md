# Cursor Switch

Save a Windows 11 pointer and text cursor setup for live training. Switch to a small white pointer for recording and bring your teaching setup back with one click.

## Open the applet

Extract the ZIP to a folder. If the folder contains **CursorSwitch.exe**, double-click it. From the source download, double-click **build.cmd** first. It builds the executable in the same folder using the .NET Framework compiler supplied with Windows 11. Run Cursor Switch in your normal signed-in desktop account.

## Save a look and switch

1. Open **Cursor Switch**. The first launch saves your current settings as **Training**, plus a separate copy of this PC's original settings.
2. To design your teaching look, open **Settings and recovery**. In **Mouse pointer settings**, choose the color and size. In **Text cursor settings**, choose whether to show a colored marker at the typing position. Return to Cursor Switch and choose **Save current as Training**.
3. Choose **Use Clean** for a white size-1 pointer, a thin text caret, and the text indicator, pointer trails and Ctrl locator turned off. Click in the applet's text field to see the typing position.
4. Choose **Use Training** to restore the saved look. **Settings and recovery** also offers **Undo last switch** and **Restore this PC's original settings**.

## Take Training to another PC

Choose **Export Training** and save the `.cursorprofile` file. Copy it and the applet to the other Windows 11 PC. Open the applet there, choose **Import Training**, select the file, then choose **Use Training**. Importing alone only replaces the saved Training slot. You can keep multiple named exports.

The profile records the Windows pointer scheme, size and color, the text indicator's state, size and color, caret thickness, mouse trails and Ctrl locator. It carries artwork for generated and custom cursors outside the Windows Cursors folder. Files inside the Windows Cursors folder are looked up by filename on the destination. Custom `.cur` or `.ani` artwork supports up to 4 MB per cursor. Saved profiles and imported artwork live in your account under `%LOCALAPPDATA%\Stringfest\CursorSwitch`.

Windows Settings may briefly appear when the text indicator changes. Switch before recording and check a short sample in your recorder. PowerToys click highlighting and recording-app cursor effects have their own switches. [Microsoft's Windows pointer and text cursor guide](https://support.microsoft.com/en-us/accessibility/windows/make-your-mouse-keyboard-and-other-input-devices-easier-to-use) · [PowerToys mouse utilities](https://learn.microsoft.com/en-us/windows/powertoys/mouse-utilities)
