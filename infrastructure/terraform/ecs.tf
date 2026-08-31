resource "aws_ecs_cluster" "main" {
  name = "jobpilot-${var.environment}-cluster"

  tags = {
    Environment = var.environment
  }
}

# CloudWatch Logs for all microservices
resource "aws_cloudwatch_log_group" "logs" {
  for_each = toset([
    "api-gateway",
    "identity-service",
    "profile-service",
    "job-search-service",
    "resume-service",
    "latex-service",
    "ai-orchestrator",
    "mcp-service"
  ])
  name              = "/ecs/jobpilot-${var.environment}-${each.key}"
  retention_in_days = 7
}

# ECS Execution Role
resource "aws_iam_role" "ecs_execution" {
  name = "jobpilot-${var.environment}-ecs-execution-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "ecs-tasks.amazonaws.com" }
    }]
  })
}

resource "aws_iam_role_policy_attachment" "ecs_execution" {
  role       = aws_iam_role.ecs_execution.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

# ECS Task Role
resource "aws_iam_role" "ecs_task" {
  name = "jobpilot-${var.environment}-ecs-task-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "ecs-tasks.amazonaws.com" }
    }]
  })
}

# Security group for all tasks
resource "aws_security_group" "ecs_tasks" {
  name        = "jobpilot-${var.environment}-ecs-tasks-sg"
  description = "Allows inbound traffic only from ALB, allow internal microservice traffic"
  vpc_id      = aws_vpc.main.id

  # Inbound from ALB
  ingress {
    from_port       = 8080
    to_port         = 8080
    protocol        = "tcp"
    security_groups = [aws_security_group.alb.id]
  }

  # Allow internal cross-talk between microservices in private subnets
  ingress {
    from_port = 8080
    to_port   = 8080
    protocol  = "tcp"
    self      = true
  }

  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = {
    Name = "jobpilot-${var.environment}-ecs-tasks-sg"
  }
}

# Common task definition setup template function or mapping
locals {
  db_host     = aws_db_instance.postgres.address
  redis_host  = aws_elasticache_replication_group.redis.primary_endpoint_address
}

# 1. Identity Service
resource "aws_ecs_task_definition" "identity" {
  family                   = "identity-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "identity-service"
    image     = "jobpilot-identity:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "ConnectionStrings__DefaultConnection", value = "Host=${local.db_host};Port=5432;Database=identity_db;Username=${var.db_username};Password=${var.db_password}" },
      { name = "Redis__ConnectionString", value = "${local.redis_host}:6379" },
      { name = "Jwt__Secret", value = var.jwt_secret }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["identity-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "identity"
      }
    }
  }])
}

resource "aws_ecs_service" "identity" {
  name            = "identity-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.identity.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 2. Profile Service
resource "aws_ecs_task_definition" "profile" {
  family                   = "profile-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "profile-service"
    image     = "jobpilot-profile:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "ConnectionStrings__DefaultConnection", value = "Host=${local.db_host};Port=5432;Database=profile_db;Username=${var.db_username};Password=${var.db_password}" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["profile-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "profile"
      }
    }
  }])
}

resource "aws_ecs_service" "profile" {
  name            = "profile-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.profile.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 3. Job Search Service
resource "aws_ecs_task_definition" "jobsearch" {
  family                   = "job-search-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "job-search-service"
    image     = "jobpilot-jobsearch:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "ConnectionStrings__DefaultConnection", value = "Host=${local.db_host};Port=5432;Database=job_db;Username=${var.db_username};Password=${var.db_password}" },
      { name = "Redis__ConnectionString", value = "${local.redis_host}:6379" },
      { name = "Tavily__ApiKey", value = var.tavily_api_key },
      { name = "Gemini__ApiKey", value = var.gemini_api_key }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["job-search-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "jobsearch"
      }
    }
  }])
}

resource "aws_ecs_service" "jobsearch" {
  name            = "job-search-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.jobsearch.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 4. Resume Service
resource "aws_ecs_task_definition" "resume" {
  family                   = "resume-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "resume-service"
    image     = "jobpilot-resume:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "ConnectionStrings__DefaultConnection", value = "Host=${local.db_host};Port=5432;Database=resume_db;Username=${var.db_username};Password=${var.db_password}" },
      { name = "Gemini__ApiKey", value = var.gemini_api_key },
      { name = "Services__ProfileService", value = "http://profile-service.local:8080" },
      { name = "Services__JobSearchService", value = "http://job-search-service.local:8080" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["resume-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "resume"
      }
    }
  }])
}

resource "aws_ecs_service" "resume" {
  name            = "resume-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.resume.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 5. LaTeX Service
resource "aws_ecs_task_definition" "latex" {
  family                   = "latex-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "512"
  memory                   = "1024"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "latex-service"
    image     = "jobpilot-latex:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["latex-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "latex"
      }
    }
  }])
}

resource "aws_ecs_service" "latex" {
  name            = "latex-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.latex.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 6. MCP Service
resource "aws_ecs_task_definition" "mcp" {
  family                   = "mcp-service"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "mcp-service"
    image     = "jobpilot-mcp:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "Gemini__ApiKey", value = var.gemini_api_key },
      { name = "Services__IdentityService", value = "http://identity-service.local:8080" },
      { name = "Services__ProfileService", value = "http://profile-service.local:8080" },
      { name = "Services__JobSearchService", value = "http://job-search-service.local:8080" },
      { name = "Services__ResumeService", value = "http://resume-service.local:8080" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["mcp-service"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "mcp"
      }
    }
  }])
}

resource "aws_ecs_service" "mcp" {
  name            = "mcp-service"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.mcp.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 7. AI Orchestrator
resource "aws_ecs_task_definition" "orchestrator" {
  family                   = "ai-orchestrator"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "ai-orchestrator"
    image     = "jobpilot-orchestrator:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "Gemini__ApiKey", value = var.gemini_api_key },
      { name = "Redis__ConnectionString", value = "${local.redis_host}:6379" },
      { name = "Services__McpService", value = "http://mcp-service.local:8080" },
      { name = "Services__ProfileService", value = "http://profile-service.local:8080" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["ai-orchestrator"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "orchestrator"
      }
    }
  }])
}

resource "aws_ecs_service" "orchestrator" {
  name            = "ai-orchestrator"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.orchestrator.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }
}

# 8. API Gateway
resource "aws_ecs_task_definition" "gateway" {
  family                   = "api-gateway"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.ecs_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([{
    name      = "api-gateway"
    image     = "jobpilot-gateway:latest"
    essential = true
    portMappings = [{ containerPort = 8080, hostPort = 8080 }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "Jwt__Secret", value = var.jwt_secret }
      # YARP yarp.json handles forwarding to local DNS endpoints e.g. identity-service.local
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.logs["api-gateway"].name
        "awslogs-region"        = var.aws_region
        "awslogs-stream-prefix" = "gateway"
      }
    }
  }])
}

resource "aws_ecs_service" "gateway" {
  name            = "api-gateway"
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.gateway.arn
  desired_count   = 1
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = aws_subnet.private[*].id
    security_groups = [aws_security_group.ecs_tasks.id]
  }

  load_balancer {
    target_group_arn = aws_lb_target_group.tg.arn
    container_name   = "api-gateway"
    container_port   = 8080
  }

  depends_on = [aws_lb_listener.listener]
}
