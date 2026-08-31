output "alb_dns_name" {
  value       = aws_lb.alb.dns_name
  description = "The public URL endpoint of the JobPilot application cluster"
}

output "postgres_endpoint" {
  value       = aws_db_instance.postgres.endpoint
  description = "The database endpoint"
}

output "redis_primary_endpoint" {
  value       = aws_elasticache_replication_group.redis.primary_endpoint_address
  description = "The Redis primary endpoint address"
}
