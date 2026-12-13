# Ansible provisioning (POS system)

Idempotent provisioning for the POS build/deploy nodes and the local
`floci-az` cloud emulator (TLS enabled on port `4577`).

## Layout

```
devops/infra/ansible/
├── ansible.cfg          # defaults (inventory, callback, host key checking, ...)
├── inventory.ini        # [build_nodes], [deploy_nodes], [floci], [all:vars]
├── group_vars/all.yml   # versions, package lists, paths, floci URLs
├── site.yml             # the two provisioning plays
└── README.md
```

## Requirements

- `ansible-core` 2.14+ (Python 3 on the controller).
- Linux hosts (or WSL). Native Windows targets are skipped, not configured.
- Root/sudo on managed hosts (`become = True` in `ansible.cfg`).

Install the only external collection used by the playbook:

```bash
ansible-galaxy collection install community.docker
# Optional, from a requirements file instead:
# ansible-galaxy collection install -r requirements.yml
```

`ansible.builtin.*` modules are bundled with ansible-core and need no install.

## Run

Run from this directory (so `ansible.cfg` and relative paths are picked up):

```bash
cd devops/infra/ansible
ansible-playbook -i inventory.ini site.yml
```

If sudo needs a password: `ansible-playbook -i inventory.ini site.yml -K`
If you are already root and sudo is not installed:
`ansible-playbook -i inventory.ini site.yml --become=false`

Useful flags: `--check` (dry run), `--diff`, `--limit floci`, `-v`.

## What it changes

**Play 1 — `build_nodes` + `deploy_nodes`**

- Installs missing base/CLI packages via `ansible.builtin.package` (apt/dnf):
  `ca-certificates`, `git`, `curl`, `unzip`, `jq`, `python3-pip`.
  `terraform` is listed in `cli_packages` but is installed from the official
  ZIP instead, because it is not in the standard distro repositories.
- Adds the Docker CE apt repo (signed key in `/etc/apt/keyrings`) or yum repo,
  then installs `docker-ce`, `docker-ce-cli`, `containerd.io`,
  `docker-buildx-plugin`, `docker-compose-plugin`.
- Adds `ansible_user` to the `docker` group and enables/starts `docker`.
- Downloads pinned `kubectl` from `dl.k8s.io` (SHA-256 verified) to
  `/usr/local/bin/kubectl`, makes it executable and runs `kubectl version --client`.
- Downloads pinned Terraform from `releases.hashicorp.com` and unzips it to
  `/usr/local/bin/terraform`, then runs `terraform version`.
- Installs Python packages `PyYAML` and `requests` with pip.
- Fetches the CA from `http://<floci_host>:4577/_floci/tls-cert` with
  `ansible.builtin.uri`, installs it into the distro trust store
  (`/usr/local/share/ca-certificates` + `update-ca-certificates` on Debian,
  `/etc/pki/ca-trust/source/anchors` + `update-ca-trust` on RHEL).

**Play 2 — `floci`**

- Ensures the Docker network `pos-net` exists.
- Ensures `floci/floci-az:latest` is running with
  `FLOCI_AZ_TLS_ENABLED=true` and host port `4577` published (idempotent,
  fixed container name).
- Verifies `https://<floci_host>:4577/metadata/endpoints` returns `200` with
  `validate_certs: true`.

## Pointing at real hosts

Replace the `localhost` lines in `inventory.ini`, for example:

```ini
[build_nodes]
build01.example.com ansible_user=ansible ansible_become=true

[deploy_nodes]
deploy01.example.com ansible_user=ansible ansible_become=true

[floci]
floci01.example.com ansible_user=ansible ansible_become=true
```

Then set `floci_host` in `group_vars/all.yml` to a name that matches the CA's
SAN/CN (a bare IP will fail `validate_certs: true`). The CA fetch URL and the
HTTPS metadata URL are templated from `floci_host` / `floci_port`. The host
that performs the final `uri` check must have the CA in its trust store — with
the default localhost inventory the same machine is in both groups, so this is
already satisfied.

## Caveats / notes

- Version pins are centralised in `group_vars/all.yml` (`kubectl_version`,
  `terraform_version`, `docker_version`). Docker apt/dnf installs are
  unpinned by default; set `docker_apt_version` / `docker_rpm_version` to pin.
- `docker_group_user` comes from `ansible_user`; changing group membership
  requires the user to log in again.
- On PEP 668 distros (e.g. Debian 12, Ubuntu 23+) the pip task may need
  `break_system_packages: true` added to the `ansible.builtin.pip` task, or a
  virtualenv. It is left off for compatibility with older pip versions.
- The floci container uses `latest`; for reproducible upgrades switch to a
  concrete tag or digest in `floci_image`.
- No Ansible run was performed while authoring these files (Ansible is not
  installed); validate with `ansible-playbook --syntax-check` on a Linux host.
