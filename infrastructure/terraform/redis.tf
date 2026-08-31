resource "aws_elasticache_subnet_group" "redis" {
  name       = "jobpilot-${var.environment}-redis-subnet"
  subnet_ids = aws_subnet.private[*].id
}

resource "aws_security_group" "redis" {
  name        = "jobpilot-${var.environment}-redis-sg"
  description = "Access to Redis from ECS tasks"
  vpc_id      = aws_vpc.main.id

  ingress {
    from_port       = 6379
    to_port         = 6379
    protocol        = "tcp"
    security_groups = [aws_security_group.ecs_tasks.id]
  }

  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = {
    Name = "jobpilot-${var.environment}-redis-sg"
  }
}

resource "aws_elasticache_replication_group" "redis" {
  replication_group_id          = "jobpilot-${var.environment}-redis"
  replication_group_description = "JobPilot Redis cluster"
  node_type                     = var.redis_node_type
  num_cache_clusters            = 1
  parameter_group_name          = "default.redis7"
  port                          = 6379
  subnet_group_name             = aws_elasticache_subnet_group.redis.name
  security_group_ids            = [aws_security_group.redis.id]

  # Set password in production if TLS is enabled.
  transit_encryption_enabled = false
  at_rest_encryption_enabled   = true

  tags = {
    Environment = var.environment
  }
}
