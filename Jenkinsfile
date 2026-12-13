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

    // Values reused by the build and the Floci checks.
    environment {
        IMAGE           = "pos-system:${env.BUILD_NUMBER}" // POS image tag for this build
        FLOCI_IMAGE     = 'floci/floci-az:latest'           // Azure emulator image
        FLOCI_CONTAINER = 'floci-az'                        // emulator container name
    }

    stages {
        // 1. Checkout — get the source code that will be tested and built.
        stage('Checkout') {
            steps {
                checkout scm // clone the configured SCM branch
            }
        }

        // 2. Frontend dependencies — install npm packages and check for vulnerable packages.
        stage('Frontend — Dependencies') {
            steps {
                dir('frontend-angular') {
                    sh 'npm ci'                       // clean install from package-lock.json
                    sh 'npm audit --audit-level=high' // fail on high/critical npm advisories
                }
            }
        }

        // 3. Frontend code — compile the Angular app and run its unit tests.
        stage('Frontend — Code Check & Unit Tests') {
            steps {
                dir('frontend-angular') {
                    sh 'npm run build'              // type-check and build the production bundle
                    sh 'npm test -- --watch=false' // run unit tests once, then exit
                }
            }
        }

        // 4. Backend dependencies — restore NuGet packages and check for vulnerable packages.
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

        // 5. Backend code — build the solution and run the .NET unit tests.
        stage('Backend — Build & Unit Tests') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet build PosBackend.slnx -c Release --no-restore' // compile in Release mode
                    sh 'dotnet test PosBackend.slnx -c Release --no-build'    // run the unit tests
                }
            }
        }

        // 6. Floci image — make sure the Azure emulator image is available on this node.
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

        // 7. Floci running — ensure the emulator is up and responding on port 4577.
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

        // 8. Build image — package the Angular UI and .NET API into one Docker image.
        stage('Build POS Image') {
            steps {
                sh 'docker build -f devops/docker/pos-system.Dockerfile -t "${IMAGE}" .'
            }
        }
    }

    post {
        success { echo 'POS pipeline PASSED — frontend, backend, Floci checks, and image build succeeded.' }
        failure { echo 'POS pipeline FAILED — inspect the failing stage console output.' }
    }
}
