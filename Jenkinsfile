pipeline {
    agent any

    options {
        timestamps()
        timeout(time: 60, unit: 'MINUTES')
        buildDiscarder(logRotator(numToKeepStr: '20', artifactNumToKeepStr: '10'))
        disableConcurrentBuilds()
    }

    parameters {
        booleanParam(name: 'DEPLOY', defaultValue: false, description: 'Deploy the packaged image to Kubernetes')
    }

    environment {
        CI_COMPOSE_PROJECT = "pos-ci-${env.BUILD_NUMBER ?: 'local'}"
        CI_COMPOSE_FILE    = 'devops/docker/compose.ci.yml'
        POS_CI_PORT        = '18080'
        SYSTEM_IMAGE       = 'localhost:5000/pos-system'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
                sh 'git rev-parse --short HEAD | tee build-commit.txt'
            }
        }

        stage('Unit Tests') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet test PosBackend.slnx -c Release --logger "trx;LogFileName=backend.trx"'
                }
                dir('frontend-angular') {
                    sh 'npm ci'
                    sh 'npm test -- --watch=false --reporter=junit --outputFile=test-results/frontend.xml'
                }
                sh '''
                    python3 - <<'PY'
import glob, os, xml.etree.ElementTree as ET
ns = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
os.makedirs('test-results', exist_ok=True)
for trx in glob.glob('**/*.trx', recursive=True):
    root = ET.parse(trx).getroot()
    suite = ET.Element('testsuite', {'name': os.path.basename(trx)})
    for result in root.findall('.//t:UnitTestResult', ns):
        case = ET.SubElement(suite, 'testcase', {
            'name': result.get('testName', 'test'),
            'classname': result.get('className', ''),
            'time': result.get('duration', '0'),
        })
        if result.get('outcome') == 'Failed':
            ET.SubElement(case, 'failure', {'message': 'Test failed'})
    out = os.path.join('test-results', os.path.basename(trx).replace('.trx', '.xml'))
    ET.ElementTree(suite).write(out, encoding='utf-8', xml_declaration=True)
PY
                '''
                junit '**/test-results/*.xml'
            }
        }

        stage('Integration Tests') {
            steps {
                withCredentials([string(credentialsId: 'pos-ci-sql-password', variable: 'MSSQL_SA_PASSWORD')]) {
                    sh '''
                        set +x
                        export SYSTEM_IMAGE="${SYSTEM_IMAGE}:latest"
                        docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" up -d --wait app
                        set +e
                        docker run --rm --network host -v "$PWD:/work" -w /work \
                            -e "POS_BASE_URL=http://127.0.0.1:${POS_CI_PORT}" \
                            python:3.13-slim python devops/scripts/smoke_test.py 2>&1 | tee integration.log
                        rc=${PIPESTATUS[0]}
                        python3 - "$rc" <<'PY'
import os, sys, xml.etree.ElementTree as ET
os.makedirs('test-results', exist_ok=True)
suite = ET.Element('testsuite', {'name': 'integration'})
case = ET.SubElement(suite, 'testcase', {'name': 'smoke_test.py', 'classname': 'integration'})
if sys.argv[1] != '0':
    log = open('integration.log', encoding='utf-8', errors='replace').read()
    failure = ET.SubElement(case, 'failure', {'message': 'Integration smoke test failed'})
    failure.text = log
ET.ElementTree(suite).write('test-results/integration.xml', encoding='utf-8', xml_declaration=True)
PY
                        exit "$rc"
                    '''
                }
                junit '**/test-results/*.xml'
            }
        }

        stage('API / E2E Tests') {
            steps {
                sh '''
                    set +e
                    docker run -i --rm --network host python:3.13-slim python - <<'PY' 2>&1 | tee e2e.log
import os, sys, urllib.request, xml.etree.ElementTree as ET
base = os.environ.get('POS_BASE_URL', 'http://127.0.0.1:18080')
checks = [('/health', 'health'), ('/', 'ui'), ('/api/products', 'products')]
suite = ET.Element('testsuite', {'name': 'e2e'})
failed = 0
for path, name in checks:
    case = ET.SubElement(suite, 'testcase', {'name': name, 'classname': 'e2e'})
    try:
        with urllib.request.urlopen(base + path, timeout=15) as response:
            body = response.read()
        if response.status != 200 or (name == 'ui' and b'<app-root' not in body):
            raise RuntimeError('unexpected response')
    except Exception as error:
        failed += 1
        ET.SubElement(case, 'failure', {'message': str(error)})
ET.ElementTree(suite).write('test-results/e2e.xml', encoding='utf-8', xml_declaration=True)
sys.exit(failed)
PY
                    rc=${PIPESTATUS[0]}
                    exit "$rc"
                '''
                junit '**/test-results/*.xml'
            }
        }

        stage('Build & Package') {
            steps {
                sh '''
                    docker build \
                      --file devops/docker/pos-system.Dockerfile \
                      --tag "${SYSTEM_IMAGE}:latest" \
                      .
                    docker image inspect "${SYSTEM_IMAGE}:latest" >/dev/null
                '''
            }
        }

        stage('Deploy') {
            when {
                expression { return params.DEPLOY }
            }
            steps {
                sh '''
                    kubectl apply -k devops/k8s/
                    kubectl -n pos set image deployment/pos-api pos-api="${SYSTEM_IMAGE}:latest"
                    kubectl -n pos rollout status deployment/pos-api --timeout=240s
                '''
            }
        }

        stage('Clean Up') {
            steps {
                sh '''
                    MSSQL_SA_PASSWORD=cleanup-only docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" down -v --remove-orphans || true
                    rm -rf test-results integration.log e2e.log build-commit.txt
                    find . -name '*.trx' -delete
                '''
            }
        }
    }

    post {
        always {
            junit allowEmptyResults: true, testResults: '**/test-results/*.xml'
            sh '''
                MSSQL_SA_PASSWORD=cleanup-only docker compose -p "${CI_COMPOSE_PROJECT}" -f "${CI_COMPOSE_FILE}" down -v --remove-orphans || true
                docker container prune -f >/dev/null 2>&1 || true
            '''
        }
        success { echo 'POS pipeline PASSED — unit, integration, E2E, build, and deploy stages completed.' }
        failure { echo 'POS pipeline FAILED — inspect the failing stage in Stage View.' }
    }
}
