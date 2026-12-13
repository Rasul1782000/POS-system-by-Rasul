





pipeline {
    agent { label 'linux' }

    options {
        timestamps()
        timeout(time: 90, unit: 'MINUTES')
        buildDiscarder(logRotator(numToKeepStr: '20', artifactNumToKeepStr: '10'))
        disableConcurrentBuilds()
        skipDefaultCheckout(true)
    }

    parameters {
        booleanParam(name: 'PUSH_IMAGES', defaultValue: false, description: 'Push the tested combined image (requires registry credentials)')
        booleanParam(name: 'RUN_K8S_ROLLOUT', defaultValue: false, description: 'Deploy the pushed combined image on main/master after manual approval')
        string(name: 'IMAGE_TAG', defaultValue: 'latest', description: 'Combined POS image tag')
        string(name: 'REGISTRY', defaultValue: 'localhost:5000', description: 'Image registry; localhost:5000 disables publishing')
        string(name: 'K8S_NAMESPACE', defaultValue: 'pos', description: 'Kubernetes namespace')
    }

    triggers {
        pollSCM('H/5 * * * *')
    }

    environment {
        SYSTEM_IMAGE = "${params.REGISTRY}/pos-system"
        IMAGE_TAG = "${params.IMAGE_TAG}"
        K8S_NAMESPACE = "${params.K8S_NAMESPACE}"
        CI_COMPOSE_FILE = 'devops/docker/compose.ci.yml'
        CI_COMPOSE_PROJECT = "pos-ci-${env.BUILD_NUMBER ?: 'local'}"
        POS_CI_PORT = '18080'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
                sh 'git rev-parse --short HEAD | tee build-commit.txt'
            }
        }

        stage('Database — isolated SQL Server availability') {
            steps {
                withCredentials([string(credentialsId: 'pos-ci-sql-password', variable: 'MSSQL_SA_PASSWORD')]) {
                    sh '''
                        set +x
                        docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" up -d --wait db
                        docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" exec -T db bash -lc '
                            if [ -x /opt/mssql-tools18/bin/sqlcmd ]; then
                              sqlcmd=/opt/mssql-tools18/bin/sqlcmd
                            elif [ -x /opt/mssql-tools/bin/sqlcmd ]; then
                              sqlcmd=/opt/mssql-tools/bin/sqlcmd
                            else
                              echo "sqlcmd is missing from the SQL Server image." >&2
                              exit 1
                            fi
                            export SQLCMDPASSWORD="${MSSQL_SA_PASSWORD}"
                            "$sqlcmd" -S localhost -U sa -C -b -Q "SET NOCOUNT ON; SELECT 1;"
                        '
                    '''
                }
            }
        }

        stage('Dependency audits and source security scan') {
            parallel {
                stage('.NET — restore and vulnerable package audit') {
                    steps {
                        dir('backend-dotnet') {
                            sh 'dotnet restore PosBackend.slnx'
                            sh '''
                                set -o pipefail
                                dotnet list PosBackend.slnx package --vulnerable --include-transitive | tee nuget-audit.txt
                                if grep -E '^[[:space:]]*>[[:space:]]+[^[:space:]]+[[:space:]]+[^[:space:]]+[[:space:]]+(Critical|High|Moderate|Low)([[:space:]]|$)' nuget-audit.txt; then
                                  echo "NuGet vulnerabilities found; see nuget-audit.txt." >&2
                                  exit 1
                                fi
                            '''
                        }
                    }
                }

                stage('Angular — install and vulnerable package audit') {
                    steps {
                        dir('frontend-angular') {
                            sh 'npm ci'
                            sh 'npm audit --audit-level=high'
                        }
                    }
                }

                stage('Trivy — source, secrets, and infrastructure') {
                    steps {
                        sh 'trivy fs --scanners vuln,secret,misconfig --skip-dirs .git,.dev-logs,node_modules,frontend-angular/node_modules,frontend-angular/dist,frontend-angular/.angular,backend-dotnet/publish,desktop-application,backend-dotnet/Pos.Api/bin,backend-dotnet/Pos.Api/obj,backend-dotnet/Pos.Desktop/bin,backend-dotnet/Pos.Desktop/obj,backend-dotnet/Pos.Api.Tests/bin,backend-dotnet/Pos.Api.Tests/obj --timeout 15m --severity HIGH,CRITICAL --exit-code 1 .'
                    }
                }
            }
        }

        stage('Backend and frontend unit tests') {
            parallel {
                stage('.NET — build and unit tests') {
                    steps {
                        dir('backend-dotnet') {
                            sh 'dotnet test PosBackend.slnx -c Release --no-restore --logger "trx;LogFileName=backend-tests.trx"'
                        }
                    }
                }

                stage('Angular — unit tests and production build') {
                    steps {
                        dir('frontend-angular') {
                            sh 'npm test -- --watch=false'
                            sh 'npm run build'
                        }
                    }
                }
            }
        }

        stage('Docker — build combined POS image') {
            steps {
                sh '''
                    docker build \
                      --file devops/docker/pos-system.Dockerfile \
                      --tag "${SYSTEM_IMAGE}:${IMAGE_TAG}" \
                      .
                    test "$(docker image inspect --format '{{.Config.User}}' "${SYSTEM_IMAGE}:${IMAGE_TAG}")" = "appuser"
                    docker image inspect --format '{{json .Config.ExposedPorts}}' "${SYSTEM_IMAGE}:${IMAGE_TAG}" | grep -q '8080/tcp'
                    if docker image inspect --format '{{range .Config.Env}}{{println .}}{{end}}' "${SYSTEM_IMAGE}:${IMAGE_TAG}" | grep -Eiq '(PASSWORD|SECRET|TOKEN|API_KEY)'; then
                      echo "The image contains a credential-like environment variable." >&2
                      exit 1
                    fi
                '''
            }
        }

        stage('Docker — vulnerability scan') {
            steps {
                sh 'trivy image --scanners vuln,secret,misconfig --severity HIGH,CRITICAL --ignore-unfixed --exit-code 1 "${SYSTEM_IMAGE}:${IMAGE_TAG}"'
            }
        }

        stage('Container integration — UI, 10 images, and 10 transactions') {
            steps {
                withCredentials([string(credentialsId: 'pos-ci-sql-password', variable: 'MSSQL_SA_PASSWORD')]) {
                    sh '''
                        set +x
                        export SYSTEM_IMAGE="${SYSTEM_IMAGE}:${IMAGE_TAG}"
                        export POS_CI_PORT="${POS_CI_PORT}"
                        docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" up -d --wait app
                        POS_BASE_URL="http://127.0.0.1:${POS_CI_PORT}" python3 devops/scripts/smoke_test.py
                    '''
                }
            }
        }

        stage('Publish combined image') {
            when { expression { return params.PUSH_IMAGES && params.REGISTRY != 'localhost:5000' } }
            steps {
                withCredentials([usernamePassword(credentialsId: 'docker-registry', usernameVariable: 'REG_USER', passwordVariable: 'REG_PASS')]) {
                    sh '''
                        set +x
                        printf '%s' "$REG_PASS" | docker login "${REGISTRY}" -u "$REG_USER" --password-stdin
                        docker push "${SYSTEM_IMAGE}:${IMAGE_TAG}"
                        docker logout "${REGISTRY}"
                    '''
                }
            }
        }

        stage('Approval gate — Kubernetes (main/master only)') {
            when {
                allOf {
                    expression { return params.RUN_K8S_ROLLOUT && params.PUSH_IMAGES && params.REGISTRY != 'localhost:5000' }
                    expression { return (env.BRANCH_NAME ?: env.GIT_BRANCH ?: '') ==~ /.*(main|master)/ }
                }
            }
            steps {
                timeout(time: 30, unit: 'MINUTES') {
                    input message: 'Deploy the tested combined POS image to Kubernetes?', ok: 'Deploy',
                          submitterParameter: 'APPROVER'
                }
            }
        }

        stage('Kubernetes — rollout combined image and verify') {
            when {
                allOf {
                    expression { return params.RUN_K8S_ROLLOUT && params.PUSH_IMAGES && params.REGISTRY != 'localhost:5000' }
                    expression { return (env.BRANCH_NAME ?: env.GIT_BRANCH ?: '') ==~ /.*(main|master)/ }
                }
            }
            steps {
                sh '''
                    kubectl apply -k devops/k8s/
                    kubectl -n "${K8S_NAMESPACE}" set image deployment/pos-api pos-api="${SYSTEM_IMAGE}:${IMAGE_TAG}"
                    kubectl -n "${K8S_NAMESPACE}" rollout status deployment/pos-api --timeout=240s
                    kubectl -n "${K8S_NAMESPACE}" get pods,svc -o wide
                    kubectl -n "${K8S_NAMESPACE}" port-forward svc/pos-frontend 18082:80 >/tmp/pos-ui-pf.log 2>&1 &
                    UI_PF=$!
                    trap 'kill "$UI_PF" 2>/dev/null || true' EXIT
                    for i in $(seq 1 30); do
                      if curl -fsS http://127.0.0.1:18082/ >/dev/null; then
                        echo "Kubernetes UI smoke check passed."
                        exit 0
                      fi
                      sleep 2
                    done
                    echo "Kubernetes UI smoke check failed." >&2
                    exit 1
                '''
            }
        }
    }

    post {
        always {
            archiveArtifacts artifacts: 'backend-dotnet/**/backend-tests.trx', allowEmptyArchive: true
            sh 'MSSQL_SA_PASSWORD=cleanup-only docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" down -v --remove-orphans'
            sh 'echo "Pipeline finished for commit $(cat build-commit.txt 2>/dev/null || echo unknown)"'
        }
        success { echo 'POS pipeline PASSED — unit tests, dependency/security scans, combined image, and DB-backed smoke tests.' }
        failure { echo 'POS pipeline FAILED — inspect the failing stage and test reports in the console log.' }
    }
}
