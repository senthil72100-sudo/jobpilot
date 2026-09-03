resource "aws_security_group" "alb" {
  name        = "jobpilot-${var.environment}-alb-sg"
  description = "Allows public HTTP traffic to ALB"
  vpc_id      = aws_vpc.main.id

  ingress {
    from_port   = 80
    to_port     = 80
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = {
    Name = "jobpilot-${var.environment}-alb-sg"
  }
}

resource "aws_lb" "alb" {
  name               = "jobpilot-${var.environment}-alb"
  internal           = false
  load_balancer_type = "application"
  security_groups    = [aws_security_group.alb.id]
  subnets            = aws_subnet.public[*].id

  tags = {
    Name        = "jobpilot-${var.environment}-alb"
    Environment = var.environment
  }
}

resource "aws_lb_target_group" "tg" {
  name        = "jobpilot-${var.environment}-tg"
  port        = 8080
  protocol    = "HTTP"
  vpc_id      = aws_vpc.main.id
  target_type = "ip"

  health_check {
    path                = "/api/v1/auth/login" # standard login path checks gateway status
    protocol            = "HTTP"
    matcher             = "200-499" # Accept 400 Bad Request/401 Unauthorized for health check as positive response
    interval            = 30
    timeout             = 5
    healthy_threshold   = 3
    unhealthy_threshold = 3
  }
}

resource "aws_lb_listener" "listener" {
  load_balancer_arn = aws_lb.alb.arn
  port              = "80"
  protocol          = "HTTP"

  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.tg.arn
  }
}
