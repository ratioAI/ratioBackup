#!/usr/bin/env python3
"""Bricht ab, wenn ein Style-Schlüssel aus App.xaml auch als Farbschlüssel in Theme.cs gesetzt wird.
Sonst überschreibt Theme.Apply den Style mit einem Pinsel und WPF wirft beim Start
„Beim Festlegen der Eigenschaft System.Windows.FrameworkElement.Style wurde eine Ausnahme ausgelöst"."""
import pathlib, re, sys
root = pathlib.Path(__file__).resolve().parent.parent / "pc" / "RatioBackup.Tray"
styles = set(re.findall(r'<Style x:Key="(\w+)"', (root / "App.xaml").read_text(encoding="utf-8")))
brushes = set(re.findall(r'Set\("(\w+)"', (root / "Theme.cs").read_text(encoding="utf-8")))
clash = styles & brushes
if clash:
    print("Gleiche Schlüssel für Style und Farbe:", ", ".join(sorted(clash)))
    sys.exit(1)
print("WPF-Schlüssel ok")
