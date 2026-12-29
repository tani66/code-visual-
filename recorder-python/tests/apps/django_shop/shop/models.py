from django.db import models


class Order(models.Model):
    item = models.CharField(max_length=50)
    quantity = models.IntegerField(default=1)

    def reserve(self):
        self.quantity += 1
        self.save()
