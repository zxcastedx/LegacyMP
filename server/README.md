# Server-side components

The recovered 0.9.1 Launcher currently hosts its legacy game relay in `launcher/RelayServer.cs`. The new network design is intended to be peer-to-peer; bootstrap/rendezvous and relay infrastructure are still under development.

The standalone `server/server.py` from the older public GitHub snapshot was not copied into this recovered-source package because it is not present in the supplied current EXE export and has not been reconciled with the recovered Launcher. Keep the existing file from your local repository if you need that legacy server while merging this package; do not assume it is compatible with Network Core.
