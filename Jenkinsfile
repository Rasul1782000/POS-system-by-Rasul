pipeline {
    agent { label 'linux' }

    options {
        timestamps()
        timeout(time: 60, unit: 'MINUTES')
        buildDiscarder(logRotator(numToKeepStr: '20'))
        disableConcurrentBuilds()
    }

    environment {
        IMAGE          = "pos-system:${env.BUILD_NUMBER}"
        FLOCI_IMAGE    = 'floci/floci-az:latest'
        FLOCI_CONTAINER = 'floci-az'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Frontend — Dependencies') {
            steps {
                dir('frontend-angular') {
                    sh 'npm ci'
                    sh 'npm audit --audit-level=high'
                }
            }
        }

        stage('Frontend — Code Check & Unit Tests') {
            steps {
                dir('frontend-angular') {
                    sh 'npm run build'
                    sh 'npm test -- --watch=false'
                }
            }
        }

        stage('Backend — Restore & Dependency Check') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet restore PosBackend.slnx'
                    sh '''
                        set -o pipefail
                        dotnet list PosBackend.slnx package --vulnerable --include-transitive | tee nuget-audit.txt
                        if grep -Eq '^[[:space:]]*>[[:space:]]+[^[:space:]]+[[:space:]]+[^[:space:]]+[[:space:]]+(Critical|High|Moderate|Low)([[:space:]]|$)' nuget-audit.txt; then
                            echo "NuGet vulnerabilities found — see nuget-audit.txt" >&2
                            exit 1
                        fi
                    '''
                }
            }
        }

        stage('Backend — Build & Unit Tests') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet build PosBackend.slnx -c Release --no-restore'
                    sh 'dotnet test PosBackend.slnx -c Release --no-build'
                }
            }
        }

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
                '''
            }
        }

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
                '''
            }
        }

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
