# TechPulse LK — Sri Lanka & Global Tech Knowledge Hub

A full-stack, zero-dependency Windows web application built to share tech knowledge, auto-update daily with Sri Lankan and international tech releases, and offer an authenticated tech mini-game (**Neural Firewall: Packet Breach**).

## Quick Start

1. Double-click **`start.bat`**, or run in PowerShell:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\server.ps1 -Port 8080
   ```
2. Open **`http://localhost:8080/`** in your browser.

## Default Admin Account
- **Email:** `admin@techpulselk.dev`
- **Username:** `admin_lk`
- **Password:** `Admin@TechLK2026`

> Change or manage roles from **Admin Studio** once signed in.

## Features Included

- **Daily Auto-Updating Tech News (`LK` + `GLOBAL`)**: Automatically fetches Sri Lankan and international tech news feeds on startup and every 24 hours (configurable in Admin Studio).
- **Tech Knowledge Hub**: Interactive engineering and tech guides with difficulty tags and formatted reader modal.
- **Top Bar Dark / Light Mode Toggle**: Instant animated switch between Cyber Obsidian (Dark) and Editorial Lab (Light), persisted in `localStorage`.
- **Optional Sign In / Sign Up + Persistent Database (`data/db.json`)**:
  - Passwords hashed with PBKDF2 (`Rfc2898DeriveBytes`) + random 16-byte salts.
  - Strictly enforces **unique usernames** (cannot repeat, checked case-insensitively).
  - Supports **Email + Password** and **Continue with Google** (works immediately in local OAuth mode, or with live Google Identity Services once you paste your Google Client ID in Admin Studio).
- **TechShield Bot Verifier**: Server-signed HMAC challenge token, one-time nonce tracking, timing check, honeypot trap, rate limiting, and interactive human slider verification.
- **Strict Admin-Only Controls & User Privacy**:
  - Public endpoints never expose user lists or active login statuses.
  - Only authenticated `admin` accounts can access Admin Studio, edit site settings/content, or view the private Users & Active Sessions table.
- **Neural Firewall Mini-Game (Login Mandatory)**: Interactive HTML5 Canvas cyber-defense arcade game with Web Audio sound synthesis and persistent personal high-score tracking.
