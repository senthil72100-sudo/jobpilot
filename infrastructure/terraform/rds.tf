resource "aws_db_subnet_group" "db" {
  name       = "jobpilot-${var.environment}-db-subnet-group"
  subnet_ids = aws_subnet.private[*].id

  tags = {
    Name = "jobpilot-${var.environment}-db-subnet-group"
  }
}

resource "aws_security_group" "db" {
  name        = "jobpilot-${var.environment}-db-sg"
  description = "Access to RDS PostgreSQL from ECS services"
  vpc_id      = aws_vpc.main.id

  # Inbound rule: allow postgres port from within the VPC private subnets (or specifically ECS tasks)
  ingress {
    from_port       = 5432
    to_port         = 5432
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
    Name = "jobpilot-${var.environment}-db-sg"
  }
}

resource "aws_db_instance" "postgres" {
  identifier             = "jobpilot-${var.environment}-db"
  allocated_storage      = 20
  max_allocated_storage  = 100
  db_name                = "identity_db"
  engine                 = "postgres"
  engine_version         = "16.1"
  instance_class         = "db.t4g.micro"
  username               = var.db_username
  password               = var.db_password
  db_subnet_group_name   = aws_db_subnet_group.db.name
  vpc_security_group_ids = [aws_security_group.db.id]
  skip_final_snapshot    = true

  tags = {
    Name = "jobpilot-${var.environment}-db-instance"
  }
}
