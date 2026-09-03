variable "aws_region" {
  type        = string
  description = "Target AWS Region"
  default     = "us-east-1"
}

variable "environment" {
  type        = string
  description = "Environment Name"
  default     = "production"
}

variable "vpc_cidr" {
  type        = string
  description = "CIDR block for the VPC"
  default     = "10.0.0.0/16"
}

variable "db_username" {
  type        = string
  description = "PostgreSQL DB username"
  default     = "jobpilot"
}

variable "db_password" {
  type        = string
  description = "PostgreSQL DB password"
  sensitive   = true
  default     = "jobpilot_prod_pass_123"
}

variable "redis_node_type" {
  type        = string
  description = "ElastiCache Redis node type"
  default     = "cache.t4g.micro"
}

variable "gemini_api_key" {
  type        = string
  description = "Gemini API key for AI Orchestration"
  sensitive   = true
}

variable "tavily_api_key" {
  type        = string
  description = "Tavily API key for job searches"
  sensitive   = true
}

variable "jwt_secret" {
  type        = string
  description = "JWT Signing Key Secret"
  sensitive   = true
}
