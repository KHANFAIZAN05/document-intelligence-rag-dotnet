# Deploying DocumentIntelligence to Your Windows 11 Pro HomeLab

This guide sets up **fully automated CD** from GitHub Actions to your **HomeLab** laptop (Windows 11 Pro, 16 GB RAM, connected via Wi-Fi) using **Docker Desktop (WSL2)** and a **self-hosted GitHub Actions runner**.

No router port-forwarding is required — the runner connects *outbound* to GitHub.

---

## One-Time Setup on the HomeLab Laptop

### 1. Install prerequisites
- **Docker Desktop** (WSL2 backend enabled, **Settings → General → Start Docker Desktop when you sign in**).
- **PowerShell 7** (`winget install Microsoft.PowerShell`).
- **Git** (`winget install Git.Git`).
- Set the laptop to **Never sleep when plugged in** (Windows Settings → System → Power).
- Give the HomeLab laptop a **fixed Wi-Fi IP** (DHCP reservation on your router, e.g. `192.168.1.50`).

### 2. Allow HomeLab firewall ports (PowerShell as Admin)
```powershell
New-NetFirewallRule -DisplayName "DocumentIntelligence HomeLab" `
  -Direction Inbound -LocalPort 5000,5001,8080 -Protocol TCP -Action Allow
```

### 3. Create server secrets file `C:\docintel\.env`
```powershell
New-Item -ItemType Directory -Force C:\docintel
# Copy .env.example from the repo into C:\docintel\.env and replace all CHANGE_ME values.
# Set HOMELAB_HOST to your HomeLab laptop's fixed Wi-Fi IP (e.g. 192.168.1.50).
```

> **16 GB RAM note:** `docker-compose.prod.yml` automatically sets `OLLAMA_MAX_LOADED_MODELS=1` and `WORKER_MAX_CONCURRENT_TASKS=1` so the laptop doesn't run out of RAM switching between `nomic-embed-text:latest` and `llama3.2:latest`. If memory still feels tight, set `OLLAMA_CHAT_MODEL=llama3.2:1b` in `C:\docintel\.env`.

### 4. Register the GitHub Actions self-hosted runner
1. Open your GitHub repo → **Settings → Actions → Runners → New self-hosted runner → Windows (x64)**.
2. Run the download & configure commands GitHub shows, adding the **`docintel-homelab`** label and installing it as a service:
   ```powershell
   .\config.cmd --url https://github.com/<owner>/<repo> --token <token> --labels docintel-homelab --runasservice
   ```
3. Confirm the runner appears **Idle (green)** under **Settings → Actions → Runners**.

---

## First Deployment

1. Trigger CD either by:
   - Pushing a release tag:
     ```powershell
     git tag v0.1.0
     git push origin v0.1.0
     ```
   - Or clicking **GitHub → Actions → CD → Run workflow** (`homelab`).
2. Wait for `package` (GitHub-hosted Ubuntu) and `deploy-homelab` (your HomeLab laptop) to finish.
   > The **first** deploy takes several minutes because `ollama-init` pulls `nomic-embed-text:latest` and `llama3.2:latest`.

### One-time Keycloak configuration (after first deploy)
1. Open `http://<HOMELAB_HOST>:8080` and sign in with `KEYCLOAK_ADMIN` / `KEYCLOAK_ADMIN_PASSWORD`.
2. Create realm **`documentIntelligenceRealm`**.
3. Create client **`docintel-web`** (Client authentication: ON, Standard flow + PKCE):
   - Valid redirect URIs: `http://<HOMELAB_HOST>:5000/signin-oidc`
   - Valid post logout redirect URIs: `http://<HOMELAB_HOST>:5000/signout-callback-oidc`
   - Copy its **Client Secret** into `KEYCLOAK_CLIENT_SECRET` in `C:\docintel\.env`.
4. Add an **Audience** protocol mapper on `docintel-web` (Included Custom Audience: `documentIntelligence-api`, Add to access token: ON).
5. Restart UI once so it picks up the client secret:
   ```powershell
   docker compose -p docintel -f docker-compose.prod.yml --env-file C:\docintel\.env up -d ui
   ```

---

## Access URLs (from any device on your Wi-Fi)

| Service | URL |
| --- | --- |
| **DocumentIntelligence UI** | `http://<HOMELAB_HOST>:5000` |
| **API Health (Ready)** | `http://<HOMELAB_HOST>:5001/health/ready` |
| **Keycloak Admin** | `http://<HOMELAB_HOST>:8080` |

## Updating Later

Every future release is completely automatic—just push a new tag (`git tag v0.2.0 && git push origin v0.2.0`) or click **Run workflow** in GitHub Actions!

