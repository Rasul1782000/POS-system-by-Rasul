# POS system — Kubernetes manifests

These manifests deploy the combined POS image into the `pos` namespace. Each API
pod serves both the Angular UI at `/` and the .NET API at `/api`.

| Resource | Purpose |
| --- | --- |
| `pos-api` Deployment + Service | Combined Angular UI and .NET API, 2 replicas on port 8080 |
| `pos-frontend` Service | UI entrypoint to the same API pods |
| `pos-api-config` ConfigMap | Non-secret API settings |
| `pos-api-secret` Secret | **Placeholder-only** secret template |

## Prerequisites

- The `pos-system` image must be available to the cluster or pushed to a registry it can pull from. `imagePullPolicy: IfNotPresent` is used.
- The API exposes `/health/live` and `/health/ready`; both services target the same pod port.

## Apply

From the repository root:

```bash
kubectl apply -k devops/k8s/
```

## Dry-run / render first

```bash
# Render the fully merged manifests locally (does not talk to the cluster)
kubectl kustomize devops/k8s/

# Or let the API server validate them without persisting anything
kubectl apply -k devops/k8s/ --dry-run=server
```

## Verify

```bash
kubectl get all -n pos
kubectl rollout status deployment/pos-api -n pos

# Check probe/config problems
kubectl describe pod -n pos -l app=pos-api
kubectl logs -n pos -l app=pos-api --tail=100

# From inside the cluster, API and UI should be reachable at:
# http://pos-api.pos.svc.cluster.local:80
# http://pos-frontend.pos.svc.cluster.local:80
```

## View the UI locally

```bash
kubectl port-forward svc/pos-frontend 8080:80 -n pos
# then open http://localhost:8080
```

You can also port-forward the API service directly: `kubectl port-forward svc/pos-api 8081:80 -n pos`.

## Secrets and configuration

- `secret.yaml` contains **placeholders only** (`REPLACE_ME_*`). Never commit real passwords, JWT keys, or storage keys.
- Recommended: let Jenkins/CI create or patch the Secret at deploy time, e.g.:

  ```bash
  kubectl create secret generic pos-api-secret -n pos \
    --from-literal=SQL_PASSWORD='...' \
    --from-literal=Jwt__SigningKey='...' \
    --from-literal=Storage__Key='...' \
    --from-literal=ConnectionStrings__DefaultConnection='Server=pos-sql.pos.svc.cluster.local,1433;Database=PosDb;User Id=pos_app;Password=...;TrustServerCertificate=True;Encrypt=False' \
    --dry-run=client -o yaml | kubectl apply -f -
  ```

  or use SealedSecrets / External Secrets Operator so values live in a secret manager.
- The connection string is stored only in `pos-api-secret` and injected via `envFrom`; the ConfigMap contains non-secret settings only.
- CORS origins, Floci metadata host, and feature flags are placeholders in `pos-api-config`. The current `Program.cs` hard-codes CORS origins; reading `Cors:AllowedOrigins` from configuration requires a small code change.
- The SQL Server itself is not deployed here; update the host `pos-sql.pos.svc.cluster.local` if your database lives elsewhere.

## Security notes

- The combined image runs as non-root UID/GID 10001 with `readOnlyRootFilesystem: true`, dropped capabilities and no privilege escalation.
- A writable `emptyDir` is mounted at `/tmp` for the API.
