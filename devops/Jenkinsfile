pipeline {
    // Use any available Jenkins node; no specific agent label is required.
    agent any

    // Housekeeping: show timestamps, cap runtime, keep 20 builds, run one build at a time.
    options {
        timestamps()
        timeout(time: 60, unit: 'MINUTES')
        buildDiscarder(logRotator(numToKeepStr: '20'))
        disableConcurrentBuilds()
    }

    // Shared values: image tag, Floci container details, and the disposable CI app stack.
    environment {
        IMAGE             = "pos-system:${env.BUILD_NUMBER}" // POS image tag for this build
        FLOCI_IMAGE       = 'floci/floci-az:latest'           // Azure emulator image
        FLOCI_CONTAINER   = 'floci-az'                        // emulator container name
        CI_COMPOSE_FILE   = 'devops/docker/compose.ci.yml'    // disposable app + SQL Server stack
        CI_COMPOSE_PROJECT = "pos-ci-${env.BUILD_NUMBER}"     // unique stack name per build
        POS_CI_PORT       = '18080'                           // host port for the app
        MSSQL_SA_PASSWORD = 'PosCI!Pass123'                   // throwaway CI database password
    }

    stages {
        // 1. Checkout — get the source code that will be tested and built.
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        // 2. Frontend packages — install npm packages and fail on high/critical advisories.
        stage('Frontend — Dependencies') {
            steps {
                dir('frontend-angular') {
                    sh 'npm ci'                       // clean install from package-lock.json
                    sh 'npm audit --audit-level=high' // check dependency/package vulnerabilities
                }
            }
        }

        // 3. Frontend code check — compile the Angular app to catch type/template errors.
        stage('Frontend — Code Check') {
            steps {
                dir('frontend-angular') {
                    sh 'npm run build' // strict type-check and production bundle build
                }
            }
        }

        // 4. Frontend tests — run the Angular/Vitest unit tests once.
        stage('Frontend — Unit Tests') {
            steps {
                dir('frontend-angular') {
                    sh 'npm test -- --watch=false' // run all *.spec.ts tests and exit
                }
            }
        }

        // 5. Backend packages — restore NuGet packages and fail on vulnerable packages.
        stage('Backend — Restore & Dependency Check') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet restore PosBackend.slnx' // download the project dependencies
                    sh '''
                        set -o pipefail
                        dotnet list PosBackend.slnx package --vulnerable --include-transitive | tee nuget-audit.txt
                        if grep -Eq '^[[:space:]]*>[[:space:]]+[^[:space:]]+[[:space:]]+[^[:space:]]+[[:space:]]+(Critical|High|Moderate|Low)([[:space:]]|$)' nuget-audit.txt; then
                            echo "NuGet vulnerabilities found — see nuget-audit.txt" >&2
                            exit 1
                        fi
                    ''' // fail the stage if any vulnerable NuGet package is listed
                }
            }
        }

        // 6. Backend build — compile the whole .NET solution in Release mode.
        stage('Backend — Build') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet build PosBackend.slnx -c Release --no-restore'
                }
            }
        }

        // 7. Backend tests — run the xUnit tests and collect code coverage.
        stage('Backend — Unit Tests') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet test PosBackend.slnx -c Release --no-build --collect:"XPlat Code Coverage"'
                }
            }
        }

        // 8. Floci image — make sure the Azure emulator image is available on this node.
        stage('Floci — Image Check') {
            steps {
                sh '''
                    if docker image inspect "${FLOCI_IMAGE}" >/dev/null 2>&1; then
                        echo "Floci image is already present: ${FLOCI_IMAGE}"
                    else
                        echo "Floci image not found locally — pulling ${FLOCI_IMAGE}"
                        docker pull "${FLOCI_IMAGE}"
                    fi
                    docker image inspect "${FLOCI_IMAGE}" --format 'Image ID: {{.Id}} — tags: {{.RepoTags}}'
                ''' // reuse the local image if present, otherwise pull it and print its ID
            }
        }

        // 9. Floci running — ensure the emulator is up and responding on port 4577.
        stage('Floci — Running Check') {
            steps {
                sh '''
                    if docker ps --filter "name=${FLOCI_CONTAINER}" --filter "status=running" --format "{{.Names}}" | grep -qx "${FLOCI_CONTAINER}"; then
                        echo "Floci container is already running."
                    else
                        docker rm -f "${FLOCI_CONTAINER}" >/dev/null 2>&1 || true
                        docker network inspect pos-net >/dev/null 2>&1 || docker network create pos-net
                        docker run -d --name "${FLOCI_CONTAINER}" --network pos-net \
                            -p 4577:4577 -e FLOCI_AZ_TLS_ENABLED=true "${FLOCI_IMAGE}"
                    fi

                    for i in $(seq 1 30); do
                        if curl -kfsS "https://127.0.0.1:4577/_floci/info" >/dev/null 2>&1; then
                            echo "Floci responded on port 4577."
                            break
                        fi
                        sleep 2
                    done

                    curl -kfsS -o /dev/null -w "floci info HTTP %{http_code}\\n" "https://127.0.0.1:4577/_floci/info"
                    curl -kfsS -o /dev/null -w "floci metadata HTTP %{http_code}\\n" "https://127.0.0.1:4577/metadata/endpoints"
                    docker ps --filter "name=${FLOCI_CONTAINER}" --filter "status=running" --format "{{.Names}} {{.Status}}" | grep -q "${FLOCI_CONTAINER}"
                ''' // start if needed, wait for readiness, then verify info + metadata endpoints
            }
        }

        // 10. Build image — package the Angular UI and .NET API into one Docker image.
        stage('Build POS Image') {
            steps {
                sh 'docker build -f devops/docker/pos-system.Dockerfile -t "${IMAGE}" .'
            }
        }

        // 11. Integration setup — start the built image with a fresh SQL Server database.
        stage('Integration — Start App') {
            steps {
                sh '''
                    set +x
                    export SYSTEM_IMAGE="${IMAGE}"
                    docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" up -d --wait app
                '''
            }
        }

        // 12. API checks — verify the health endpoints and product API respond over HTTP.
        stage('Integration — API Health') {
            steps {
                sh '''
                    for i in $(seq 1 60); do
                        if curl -fsS "http://127.0.0.1:${POS_CI_PORT}/health/live" >/dev/null 2>&1; then
                            break
                        fi
                        sleep 2
                    done
                    curl -fsS -o /dev/null -w "health/live HTTP %{http_code}\\n" "http://127.0.0.1:${POS_CI_PORT}/health/live"
                    curl -fsS -o /dev/null -w "health HTTP %{http_code}\\n" "http://127.0.0.1:${POS_CI_PORT}/health"
                    curl -fsS -o /dev/null -w "products HTTP %{http_code}\\n" "http://127.0.0.1:${POS_CI_PORT}/api/products"
                ''' // poll liveness, then check health and API endpoints return HTTP 200
            }
        }

        // 13. Smoke test — verify UI, 10 products/images, and 10 committed sales with stock updates.
        stage('Integration — Smoke Test') {
            steps {
                sh '''
                    set +x
                    POS_BASE_URL="http://127.0.0.1:${POS_CI_PORT}" python3 devops/scripts/smoke_test.py
                '''
            }
        }
    }

    post {
        always {
            // Always remove the disposable app/database stack; leave Floci running for inspection.
            sh 'docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" down -v --remove-orphans || true'
        }
        success { echo 'POS pipeline PASSED — frontend, backend, Floci, and integration tests succeeded.' }
        failure { echo 'POS pipeline FAILED — inspect the failing stage console output.' }
    }
}
