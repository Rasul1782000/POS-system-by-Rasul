# DevOps assets

This directory contains deployment and CI/CD files for the POS application:

- `docker/pos-system.Dockerfile` — one runtime image containing the Angular UI and .NET API.
- `docker/compose.ci.yml` — disposable SQL Server and application stack for CI integration tests.
- `scripts/smoke_test.py` — exercises the combined image and database with test-only products and sales.
- `docker/` also retains standalone API/frontend Dockerfiles for reference.
- `infra/terraform/` — Terraform configuration and Floci Azure emulator setup.
- `infra/ansible/` — Ansible provisioning.
- `k8s/` — Kubernetes manifests and usage notes.
- `../Jenkinsfile` — canonical CI/CD pipeline at the repository root.
  `devops/Jenkinsfile` is a legacy copy kept for jobs configured with the old path.

Configure Jenkins Pipeline jobs as **Pipeline script from SCM** with script path
`Jenkinsfile` at the repository root (SCM: Git, branch `*/main`).
The Linux agent needs Docker Compose, .NET SDK 10, Node.js 24, Python 3, Trivy,
and kubectl if deployments are enabled. Add a Jenkins **Secret text** credential
named `pos-ci-sql-password` for the temporary SQL Server container. Add a
`docker-registry` username/password credential only when publishing images.

## Pipeline plan

1. Check out the repository and verify the isolated SQL Server with `SELECT 1`.
2. Audit NuGet and npm dependency advisories; scan source, secrets, Dockerfiles,
   Kubernetes manifests, and Terraform with Trivy (generated dependency/build
   directories are excluded).
3. Run .NET unit tests and Angular unit tests, then produce the Angular production build.
4. Build `pos-system:<tag>` from the repository root. The multi-stage Dockerfile builds
   Angular, publishes the .NET API, and places the Angular output under the API's
   `wwwroot`, so one container serves both UI and API.
5. Scan the built image for high/critical findings and verify its non-root user,
   exposed port, and environment do not contain credential-like settings.
6. Start the image against a fresh SQL Server database; exercise the UI, 10 product
   records with real image assets, and 10 completed sales including stock updates.
   The database is removed at the end of the run.
7. Optionally publish the verified image. Kubernetes rollout is limited to
   main/master, requires a pushed image, and pauses for approval.

To run the combined container locally and open the UI, build from the repository root:

```sh
docker build -f devops/docker/pos-system.Dockerfile -t pos-system:local .
docker run --rm -p 8080:8080 pos-system:local
```

Open `http://localhost:8080`. The Photino desktop shell is a native Windows
application and is not included in this Linux web/API container.
