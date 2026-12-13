pipeline {
    agent { label 'linux' }

    environment {
        IMAGE = "pos-system:${env.BUILD_NUMBER}"
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Build') {
            steps {
                sh 'docker build -f devops/docker/pos-system.Dockerfile -t "${IMAGE}" .'
            }
        }

        stage('Test') {
            steps {
                dir('backend-dotnet') {
                    sh 'dotnet test PosBackend.slnx -c Release'
                }
                dir('frontend-angular') {
                    sh 'npm ci'
                    sh 'npm test -- --watch=false'
                }
            }
        }
    }
}
